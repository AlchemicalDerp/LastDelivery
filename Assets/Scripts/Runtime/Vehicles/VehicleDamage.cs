using System;
using System.Collections.Generic;
using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// What bullets and crashes do to a car: dents in the body panels, bullet holes, broken windows,
    /// steam from a holed radiator, flat tyres and an engine that misfires, smokes and dies. The
    /// mechanical state lives in <see cref="VehicleDamageState"/>; this applies hits to it and shows it.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleDamage : MonoBehaviour, IShootable
    {
        [Tooltip("Body panels made of subdivided meshes, so they can dent.")]
        [SerializeField] MeshFilter[] panels;
        [SerializeField] VehicleGlass[] windows;
        [SerializeField] ParticleSystem steam;
        [SerializeField] ParticleSystem smoke;
        [SerializeField] Material holeMaterial;
        [SerializeField] float dentRadius = 0.55f;
        [SerializeField] float maxDentDepth = 0.16f;
        [SerializeField] int maxHoles = 40;

        VehicleController vehicle;
        float lastImpactAt = float.NegativeInfinity;
        float lastImpact;
        VehicleDamageState damageState;
        readonly Dictionary<MeshFilter, Mesh> originalMeshes = new Dictionary<MeshFilter, Mesh>();
        readonly Queue<GameObject> holes = new Queue<GameObject>();

        public VehicleDamageState State
        {
            get
            {
                if (damageState == null)
                {
                    var c = vehicle != null ? vehicle : GetComponent<VehicleController>();
                    damageState = new VehicleDamageState(c != null && c.Definition != null ? c.Definition.damage : DamageSettings.Default);
                }
                return damageState;
            }
        }

        public int DentCount { get; private set; }
        public int HoleCount => holes.Count;
        public int BrokenWindows
        {
            get
            {
                int n = 0;
                if (windows != null)
                    foreach (var w in windows)
                        if (w != null && w.IsBroken)
                            n++;
                return n;
            }
        }
        public int WindowCount => windows?.Length ?? 0;

        /// <summary>Raised when the engine dies.</summary>
        public event Action Stalled;
        /// <summary>Raised on any new damage: a hit part, a dent, a broken window.</summary>
        public event Action Damaged;

        void Awake()
        {
            vehicle = GetComponent<VehicleController>();
            _ = State;
        }

        public void Configure(MeshFilter[] bodyPanels, VehicleGlass[] glass, ParticleSystem steamParticles,
            ParticleSystem smokeParticles, Material bulletHole)
        {
            panels = bodyPanels;
            windows = glass;
            steam = steamParticles;
            smoke = smokeParticles;
            holeMaterial = bulletHole;
        }

        void Update()
        {
            var s = State;
            SetRate(steam, s.SteamAmount * 45f);
            SetRate(smoke, s.SmokeAmount * 30f);
        }

        static void SetRate(ParticleSystem system, float rate)
        {
            if (system == null)
                return;
            var emission = system.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !system.isPlaying)
                system.Play();
        }

        internal void NotifyStalled() => Stalled?.Invoke();

        // ------------------------------------------------------------------ Bullets

        public void TakeShot(in DamageInfo info, Collider part)
        {
            var kind = VehiclePartKind.Body;
            int wheel = -1;
            if (part != null && part.TryGetComponent(out VehiclePart marker))
            {
                kind = marker.Kind;
                wheel = marker.WheelIndex;
            }
            var s = State;
            switch (kind)
            {
                case VehiclePartKind.Engine:
                    s.DamageEngine(info.amount);
                    break;
                case VehiclePartKind.Radiator:
                    s.DamageRadiator(info.amount);
                    // Through the grille and into the block, a little.
                    s.DamageEngine(info.amount * 0.2f);
                    break;
                case VehiclePartKind.Tire:
                    s.Puncture(wheel);
                    break;
            }
            if (kind != VehiclePartKind.Tire)
                AddHole(info.point, -info.direction, part != null ? part.transform : transform);
            vehicle.Body.WakeUp();
            Damaged?.Invoke();
        }

        void AddHole(Vector3 point, Vector3 normal, Transform parent)
        {
            if (holeMaterial == null)
                return;
            GameObject hole;
            if (holes.Count >= maxHoles)
            {
                hole = holes.Dequeue();
            }
            else
            {
                hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hole.name = "Bullet Hole";
                Destroy(hole.GetComponent<Collider>());
                var renderer = hole.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = holeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            hole.transform.SetParent(parent, true);
            hole.transform.SetPositionAndRotation(point + normal * 0.004f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            float size = UnityEngine.Random.Range(0.035f, 0.05f);
            hole.transform.localScale = Vector3.one;
            var lossy = hole.transform.lossyScale;
            hole.transform.localScale = new Vector3(size / Mathf.Max(1e-4f, lossy.x), size / Mathf.Max(1e-4f, lossy.y), 1f / Mathf.Max(1e-4f, lossy.z));
            holes.Enqueue(hole);
        }

        // ------------------------------------------------------------------ Crashes

        /// <summary>
        /// How hard a blow was, N·s. PhysX spreads a crash over each hull collider that touches and
        /// over the next few steps, so the impulse of the first contact alone reads far too low (a
        /// 15 m/s wall hit showed a tenth of the car's momentum). The closing speed along the contact
        /// normal times the effective mass is the momentum the crash has to take out.
        /// </summary>
        public static float ImpactImpulse(Collision collision, Rigidbody body)
        {
            float reported = collision.impulse.magnitude;
            if (collision.contactCount == 0 || body == null)
                return reported;
            var normal = collision.GetContact(0).normal;
            float closing = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            float mass = body.mass;
            var other = collision.rigidbody;
            if (other != null && !other.isKinematic)
                mass = mass * other.mass / (mass + other.mass);
            return Mathf.Max(reported, closing * mass);
        }

        void OnCollisionEnter(Collision collision)
        {
            var settings = vehicle.Spec.damage;
            float impulse = ImpactImpulse(collision, vehicle.Body);
            if (impulse < settings.impactThreshold || collision.contactCount == 0)
                return;
            // One crash touches several hull boxes at once; count it once.
            if (Time.time - lastImpactAt < 0.15f && impulse <= lastImpact * 1.2f)
                return;
            lastImpactAt = Time.time;
            lastImpact = impulse;
            var contact = collision.GetContact(0);
            float excess = impulse - settings.impactThreshold;

            // Push the panels in along the direction of the blow.
            Vector3 into = -contact.normal;
            if (Vector3.Dot(into, contact.point - vehicle.Body.worldCenterOfMass) > 0f)
                into = -into;
            float depth = Mathf.Clamp(excess / 45000f, 0.02f, maxDentDepth);
            Dent(contact.point, into, depth);

            // Hits to the nose reach the radiator and the engine behind it.
            Vector3 local = transform.InverseTransformPoint(contact.point);
            float noseZ = vehicle.Spec.body.wheelbase * 0.5f + 0.1f;
            var s = State;
            if (local.z > noseZ)
            {
                s.DamageRadiator(excess * settings.frontImpactDamage * 1.5f);
                s.DamageEngine(excess * settings.frontImpactDamage);
            }

            if (impulse > settings.glassBreakImpulse)
                BreakWindowsNear(contact.point, impulse > settings.glassBreakImpulse * 2f ? 2 : 1, into);
            Damaged?.Invoke();
        }

        void BreakWindowsNear(Vector3 point, int count, Vector3 direction)
        {
            if (windows == null)
                return;
            for (int n = 0; n < count; n++)
            {
                VehicleGlass nearest = null;
                float best = 3.5f;
                foreach (var w in windows)
                {
                    if (w == null || w.IsBroken)
                        continue;
                    float d = Vector3.Distance(w.transform.position, point);
                    if (d < best)
                    {
                        best = d;
                        nearest = w;
                    }
                }
                if (nearest == null)
                    return;
                nearest.Break(nearest.transform.position, direction);
            }
        }

        /// <summary>Pushes body-panel vertices near a point inward, with a smooth falloff.</summary>
        public void Dent(Vector3 point, Vector3 direction, float depth)
        {
            if (panels == null)
                return;
            bool any = false;
            direction.Normalize();
            foreach (var filter in panels)
            {
                if (filter == null)
                    continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer != null && renderer.bounds.SqrDistance(point) > dentRadius * dentRadius)
                    continue;
                if (!originalMeshes.ContainsKey(filter))
                {
                    originalMeshes[filter] = filter.sharedMesh;
                    filter.mesh = Instantiate(filter.sharedMesh);
                }
                var mesh = filter.mesh;
                var vertices = mesh.vertices;
                var t = filter.transform;
                bool moved = false;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = t.TransformPoint(vertices[i]);
                    float d = Vector3.Distance(world, point);
                    if (d >= dentRadius)
                        continue;
                    float falloff = 1f - d / dentRadius;
                    world += direction * depth * falloff * falloff;
                    vertices[i] = t.InverseTransformPoint(world);
                    moved = true;
                }
                if (!moved)
                    continue;
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                any = true;
            }
            if (any)
                DentCount++;
        }

        /// <summary>Puts everything back: for the garage and the test track.</summary>
        public void Repair()
        {
            damageState = null;
            _ = State;
            foreach (var pair in originalMeshes)
            {
                if (pair.Key == null)
                    continue;
                var dented = pair.Key.sharedMesh;
                pair.Key.sharedMesh = pair.Value;
                if (dented != null && dented != pair.Value)
                    Destroy(dented);
            }
            originalMeshes.Clear();
            DentCount = 0;
            while (holes.Count > 0)
            {
                var hole = holes.Dequeue();
                if (hole != null)
                    Destroy(hole);
            }
            if (windows != null)
                foreach (var w in windows)
                    w?.Restore();
            SetRate(steam, 0f);
            SetRate(smoke, 0f);
            Damaged?.Invoke();
        }
    }
}
