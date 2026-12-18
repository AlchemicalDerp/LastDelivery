using UnityEngine;

namespace LastDelivery.Combat
{
    /// <summary>
    /// A gun lying on the floor (dropped by a dead enemy or placed in a level). Walking over one you
    /// already carry takes its ammo; a new gun is picked up with Interact.
    /// </summary>
    public sealed class WeaponPickup : MonoBehaviour
    {
        [SerializeField] WeaponDefinition weapon;
        [SerializeField] int rounds = 12;
        [SerializeField] float reach = 1.4f;

        public WeaponDefinition Weapon => weapon;
        public int Rounds => rounds;
        public bool Taken { get; private set; }

        static readonly System.Collections.Generic.List<WeaponPickup> All = new();
        public static System.Collections.Generic.IReadOnlyList<WeaponPickup> Active => All;

        public void Configure(WeaponDefinition definition, int roundCount)
        {
            weapon = definition;
            rounds = roundCount;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool InReach(Vector3 position) =>
            !Taken && (position - transform.position).sqrMagnitude <= reach * reach;

        public void MarkTaken()
        {
            Taken = true;
            gameObject.SetActive(false);
        }

        /// <summary>Drops a copy of <paramref name="model"/> (or a plain box) on the floor as a pickup.</summary>
        public static WeaponPickup Drop(WeaponDefinition definition, int roundCount, Vector3 position, GameObject model)
        {
            GameObject go;
            if (model != null)
            {
                go = Instantiate(model);
                go.SetActive(true);
                foreach (var c in go.GetComponentsInChildren<Collider>())
                    Destroy(c);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(0.1f, 0.1f, 0.5f);
            }
            go.name = $"Pickup ({definition.displayName})";
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.06f,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 90f));
            var pickup = go.AddComponent<WeaponPickup>();
            pickup.Configure(definition, roundCount);
            return pickup;
        }
    }
}
