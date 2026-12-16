using System;
using UnityEngine;

namespace LastDelivery.Core
{
    /// <summary>
    /// The two graphics presets from the design doc: Normal (60 fps at 1080p on a mid-range PC)
    /// and Low (30 fps on a laptop with integrated graphics). Each is a Unity quality level with its
    /// own URP asset, set up by the project setup script.
    /// </summary>
    public static class QualityPresets
    {
        public const string Normal = "Normal";
        public const string Low = "Low";

        public static string Current => QualitySettings.names[QualitySettings.GetQualityLevel()];
        public static bool IsLow => Current == Low;

        /// <summary>The preset F9 switches to from <paramref name="current"/>.</summary>
        public static string Next(string current) => current == Normal ? Low : Normal;

        public static bool TryApply(string presetName)
        {
            int index = Array.IndexOf(QualitySettings.names, presetName);
            if (index < 0)
                return false;
            QualitySettings.SetQualityLevel(index, applyExpensiveChanges: true);
            return true;
        }
    }
}
