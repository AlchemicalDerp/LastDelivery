using LastDelivery.Combat;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>A car window: breaks when shot through or in a hard crash, showering a few shards.</summary>
    public sealed class VehicleGlass : MonoBehaviour, IBreakable
    {
        [SerializeField] Renderer pane;
        [SerializeField] ParticleSystem shards;

        Collider paneCollider;

        public bool IsBroken { get; private set; }

        void Awake()
        {
            paneCollider = GetComponent<Collider>();
            if (pane == null)
                pane = GetComponent<Renderer>();
        }

        public void Configure(Renderer renderer, ParticleSystem shardParticles)
        {
            pane = renderer;
            shards = shardParticles;
        }

        public bool Break(Vector3 point, Vector3 direction)
        {
            if (IsBroken)
                return false;
            IsBroken = true;
            if (pane != null)
                pane.enabled = false;
            if (paneCollider != null)
                paneCollider.enabled = false;
            if (shards != null)
            {
                var emit = new ParticleSystem.EmitParams(); // world-space system: positions are world points
                for (int i = 0; i < 24; i++)
                {
                    emit.position = point + Random.insideUnitSphere * 0.25f;
                    emit.velocity = direction.normalized * Random.Range(0.5f, 2.5f) + Random.insideUnitSphere * 1.5f + Vector3.up;
                    emit.startSize = Random.Range(0.015f, 0.05f);
                    emit.startLifetime = Random.Range(0.8f, 1.6f);
                    shards.Emit(emit, 1);
                }
            }
            return true;
        }

        public void Restore()
        {
            IsBroken = false;
            if (pane != null)
                pane.enabled = true;
            if (paneCollider != null)
                paneCollider.enabled = true;
        }
    }
}
