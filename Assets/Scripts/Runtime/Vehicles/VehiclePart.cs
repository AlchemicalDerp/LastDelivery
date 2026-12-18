using UnityEngine;

namespace LastDelivery.Vehicles
{
    public enum VehiclePartKind
    {
        Body,
        Engine,
        Radiator,
        Tire,
    }

    /// <summary>Marks a collider of a car as a part that bullets damage: the hood, the grille, a tyre.</summary>
    public sealed class VehiclePart : MonoBehaviour
    {
        [SerializeField] VehiclePartKind kind;
        [Tooltip("For tyres: front left 0, front right 1, rear left 2, rear right 3.")]
        [SerializeField] int wheelIndex = -1;

        public VehiclePartKind Kind => kind;
        public int WheelIndex => wheelIndex;

        public void Set(VehiclePartKind partKind, int wheel = -1)
        {
            kind = partKind;
            wheelIndex = wheel;
        }
    }
}
