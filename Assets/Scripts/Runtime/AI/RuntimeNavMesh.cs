using Unity.AI.Navigation;
using UnityEngine;

namespace LastDelivery.AI
{
    /// <summary>
    /// Bakes the nav mesh when the scene loads, before any enemy wakes up. The greybox rooms are
    /// small enough that this takes a few milliseconds, and it keeps the scene builders free of
    /// baked-data assets. Milestone 4 revisits this for the open city (streamed, prebaked tiles).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(NavMeshSurface))]
    public sealed class RuntimeNavMesh : MonoBehaviour
    {
        public float BakeMilliseconds { get; private set; }

        void Awake()
        {
            var surface = GetComponent<NavMeshSurface>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            surface.BuildNavMesh();
            BakeMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
            Debug.Log($"[NavMesh] Baked in {BakeMilliseconds:F1} ms");
        }
    }
}
