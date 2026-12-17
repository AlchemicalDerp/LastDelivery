using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>
    /// Pooled hit and shot effects for a scene: impact puffs (dust on walls, dark spray on people)
    /// and tracer lines. The scene builder sets up the particle system and materials.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem impacts;
        [SerializeField] Material tracerMaterial;
        [SerializeField] Color dustColor = new Color(0.55f, 0.5f, 0.45f, 0.8f);
        [SerializeField] Color fleshColor = new Color(0.25f, 0.02f, 0.02f, 0.9f);
        [SerializeField] int tracerPoolSize = 12;

        public static CombatEffects Instance { get; private set; }

        readonly List<(LineRenderer line, float until)> tracers = new();
        int nextTracer;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < tracerPoolSize; i++)
            {
                var go = new GameObject("Tracer");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = tracerMaterial;
                line.positionCount = 2;
                line.widthMultiplier = 0.012f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                tracers.Add((line, 0f));
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            for (int i = 0; i < tracers.Count; i++)
                if (tracers[i].line.enabled && Time.time > tracers[i].until)
                    tracers[i].line.enabled = false;
        }

        public void Impact(Vector3 point, Vector3 normal, bool flesh)
        {
            if (impacts == null)
                return;
            int count = flesh ? 10 : 14;
            var emit = new ParticleSystem.EmitParams
            {
                startColor = flesh ? fleshColor : dustColor,
                applyShapeToPosition = false,
            };
            Vector3 n = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                emit.position = point + n * 0.02f;
                emit.velocity = (n + Random.insideUnitSphere * 0.7f).normalized * Random.Range(0.6f, flesh ? 2.2f : 3.5f);
                emit.startSize = Random.Range(0.03f, flesh ? 0.08f : 0.12f);
                emit.startLifetime = Random.Range(0.25f, 0.7f);
                impacts.Emit(emit, 1);
            }
        }

        public void Tracer(Vector3 from, Vector3 to)
        {
            if (tracers.Count == 0)
                return;
            var (line, _) = tracers[nextTracer];
            line.SetPosition(0, from);
            line.SetPosition(1, Vector3.Lerp(from, to, 0.85f));
            line.enabled = true;
            tracers[nextTracer] = (line, Time.time + 0.035f);
            nextTracer = (nextTracer + 1) % tracers.Count;
        }
    }
}
