using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Game
{
    /// <summary>
    /// Where things are on the vehicle test track (a closed pier yard at night), shared by the scene
    /// builder and the play-mode tests so the two can't drift apart. +Z is north, up the lanes.
    /// </summary>
    public static class VehicleTrackLayout
    {
        public const string SceneName = "Vehicle_Track";
        public const string PlayerCarName = "Escape Car (1946 Marlowe Six)";
        public const string TargetCarName = "Target Car (parked)";

        /// <summary>The yard: x -110..90, z -215..215, ground at y 0.</summary>
        public static readonly Vector3 YardCenter = new Vector3(-10f, 0f, 0f);
        public static readonly Vector3 YardSize = new Vector3(200f, 0f, 430f);

        public const float LaneStartZ = -175f;
        public const float LaneEndZ = 190f;
        public const float LaneHalfLength = 190f;
        /// <summary>Dry asphalt test lane, x -8..-2.</summary>
        public const float DryLaneX = -5f;
        /// <summary>Hosed-down asphalt test lane, x 2..8; always wet.</summary>
        public const float WetLaneX = 5f;
        public const float LaneWidth = 6f;
        /// <summary>Belgian block strip, x 14..22: dry south of z 0, wet north of it.</summary>
        public const float BelgianBlockX = 18f;
        public const float BelgianBlockWidth = 8f;
        /// <summary>Rougher cobblestone strip, x 26..32, dry.</summary>
        public const float CobbleX = 29f;
        public const float CobbleWidth = 6f;
        /// <summary>Hit the brakes at the board; lines every 10 m after it measure the stop.</summary>
        public const float BrakeBoardZ = 40f;

        public static readonly Vector3 DrySkidpad = new Vector3(-60f, 0f, -60f);
        public static readonly Vector3 WetSkidpad = new Vector3(-60f, 0f, 60f);
        public const float SkidpadRadius = 25f;
        public const float SkidpadSize = 64f;

        public static readonly Vector3 SlalomStart = new Vector3(42f, 0f, -120f);
        public const float SlalomSpacing = 15f;
        public const int SlalomCount = 7;
        public static readonly Vector3 CrashWall = new Vector3(67f, 0f, 150f);
        public static readonly Vector3 TargetCar = new Vector3(45f, 0f, 60f);
        public const float TargetCarYaw = 90f;
        public static readonly Vector3 Garage = new Vector3(65f, 0f, -150f);

        public static readonly Vector3 PlayerCarStart = new Vector3(DryLaneX, 0f, LaneStartZ);
        public static readonly Vector3 EnzoStart = new Vector3(DryLaneX - 2.4f, 0.05f, LaneStartZ + 0.5f);

        /// <summary>
        /// The perf-run lap: a rounded rectangle up the dry lane and back down the west side,
        /// turning left. Points every ~10 m on the straights and every 15° round the corners, with
        /// speeds (m/s) that ease off for the corners.
        /// </summary>
        public static void Lap(out Vector3[] points, out float[] speeds)
        {
            const float west = -90f, east = DryLaneX, south = -170f, north = 170f, r = 30f;
            const float straight = 17f, corner = 11f;
            var p = new List<Vector3>();
            var s = new List<float>();
            void Line(Vector3 a, Vector3 b)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 10f));
                for (int i = 0; i < n; i++)
                {
                    p.Add(Vector3.Lerp(a, b, i / (float)n));
                    s.Add(straight);
                }
            }
            void Arc(Vector3 centre, float fromDeg)
            {
                // Counter-clockwise (left turns) seen from above, 90° per corner.
                for (int i = 0; i < 6; i++)
                {
                    float a = (fromDeg + i * 15f) * Mathf.Deg2Rad;
                    p.Add(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    s.Add(corner);
                }
            }
            Line(new Vector3(east, 0f, south + r), new Vector3(east, 0f, north - r));
            Arc(new Vector3(east - r, 0f, north - r), 0f);
            Line(new Vector3(east - r, 0f, north), new Vector3(west + r, 0f, north));
            Arc(new Vector3(west + r, 0f, north - r), 90f);
            Line(new Vector3(west, 0f, north - r), new Vector3(west, 0f, south + r));
            Arc(new Vector3(west + r, 0f, south + r), 180f);
            Line(new Vector3(west + r, 0f, south), new Vector3(east - r, 0f, south));
            Arc(new Vector3(east - r, 0f, south + r), 270f);
            points = p.ToArray();
            speeds = s.ToArray();
        }
    }
}
