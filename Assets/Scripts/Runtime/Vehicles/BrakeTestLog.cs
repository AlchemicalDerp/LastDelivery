using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>One hard stop: how fast, how far, how hot the drums were and how wet the road.</summary>
    public struct StopRecord
    {
        public float startMph;
        public float distance;
        public float startTemperature;
        public float endTemperature;
        public float wetness;
        public SurfaceKind surface;
        public bool wheelsLocked;
    }

    /// <summary>
    /// Watches for hard stops and writes down each one, so the track can show fade and wet grip in
    /// numbers: the same 40 mph stop gets longer as the drums heat and longer still on wet stone.
    /// A stop counts from a firm press of the brake above 15 mph to a standstill; letting off spoils it.
    /// </summary>
    public sealed class BrakeTestLog
    {
        public const int Capacity = 6;
        public const float MinStartSpeed = 6.7f; // 15 mph
        public const float FirmPedal = 0.6f;

        readonly List<StopRecord> records = new List<StopRecord>();
        bool recording;
        StopRecord current;
        Vector3 start;

        public IReadOnlyList<StopRecord> Records => records;
        public bool Recording => recording;
        public StopRecord? Last => records.Count > 0 ? records[records.Count - 1] : (StopRecord?)null;

        /// <summary>Feed one step of the car's state. Returns true when a stop has just been recorded.</summary>
        public bool Step(Vector3 position, float speed, float brake, float temperature, float wetness, SurfaceKind surface, bool locked)
        {
            speed = Mathf.Abs(speed);
            if (!recording)
            {
                if (brake >= FirmPedal && speed >= MinStartSpeed)
                {
                    recording = true;
                    start = position;
                    current = new StopRecord
                    {
                        startMph = speed * VehicleController.MetersPerSecondToMph,
                        startTemperature = temperature,
                        wetness = wetness,
                        surface = surface,
                    };
                }
                return false;
            }

            current.wheelsLocked |= locked;
            current.wetness = Mathf.Max(current.wetness, wetness);
            if (brake < FirmPedal * 0.5f)
            {
                recording = false;
                return false;
            }
            if (speed > 0.3f)
                return false;

            recording = false;
            Vector3 travelled = position - start;
            travelled.y = 0f;
            current.distance = travelled.magnitude;
            current.endTemperature = temperature;
            records.Add(current);
            if (records.Count > Capacity)
                records.RemoveAt(0);
            return true;
        }

        public void Clear()
        {
            records.Clear();
            recording = false;
        }
    }
}
