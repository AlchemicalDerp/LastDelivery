using System;
using LastDelivery.Vehicles;
using UnityEditor;
using static LastDelivery.EditorTools.EditorAssetUtil;

namespace LastDelivery.EditorTools
{
    /// <summary>
    /// Creates the Milestone 3 car and garage parts under Assets/Data/Vehicles. Each asset carries a
    /// data version: values are written when the asset is created or when this file's version is
    /// newer, so inspector tuning survives a rerun until the defaults themselves change.
    /// </summary>
    public static class VehicleData
    {
        /// <summary>Bump when the defaults below change and existing assets should take them.</summary>
        public const int Version = 2;

        public const string Folder = "Assets/Data/Vehicles";
        public const string SedanPath = Folder + "/Sedan.asset";
        public const string PartsFolder = Folder + "/Tuning";

        public static VehicleDefinition Sedan => AssetDatabase.LoadAssetAtPath<VehicleDefinition>(SedanPath);

        // TODO(history): prices are rough 1948 guesses for used and junkyard parts; check against period catalogs.
        static readonly (string id, string name, TuningCategory category, int price, string description, Func<TuningModifiers, TuningModifiers> mods)[] PartSpecs =
        {
            ("milled_head", "Milled cylinder head", TuningCategory.Engine, 45,
                "Shaved for compression. A little more pull everywhere.", m => { m.torqueScale = 1.08f; return m; }),
            ("dual_carbs", "Dual carburetors", TuningCategory.Engine, 70,
                "Two carburetors on a new manifold: more power and it revs higher.", m => { m.torqueScale = 1.10f; m.redlineAdd = 200f; return m; }),
            ("split_exhaust", "Split exhaust manifold", TuningCategory.Engine, 35,
                "Breathes freer, and you'll hear it coming.", m => { m.torqueScale = 1.05f; return m; }),
            ("lowering_blocks", "Lowering blocks", TuningCategory.Suspension, 15,
                "Drops the car an inch and a half: less lean, a harsher ride.", m => { m.rideHeightAdd = -0.04f; return m; }),
            ("heavy_springs", "Heavy-duty springs and shocks", TuningCategory.Suspension, 40,
                "Police-package springs, stiffer shocks and a thicker sway bar.", m => { m.springScale = 1.35f; m.damperScale = 1.4f; m.antiRollScale = 1.5f; return m; }),
            ("hard_linings", "Hard brake linings", TuningCategory.Brakes, 20,
                "Harder linings bite a little more and take more heat before they fade.", m => { m.brakeForceScale = 1.1f; m.fadeStartAdd = 60f; return m; }),
            ("big_drums", "Bigger brake drums", TuningCategory.Brakes, 55,
                "Wider drums from a heavier car: more stopping and more metal to soak up heat.", m => { m.brakeForceScale = 1.15f; m.brakeHeatCapacityScale = 1.35f; return m; }),
            ("racing_tires", "Racing-compound tires", TuningCategory.Tires, 60,
                "Softer rubber from the dirt tracks. Grips better, wears faster.", m => { m.gripScale = 1.08f; m.wetGripScale = 1.05f; return m; }),
        };

        public static TuningPart[] Parts
        {
            get
            {
                var parts = new TuningPart[PartSpecs.Length];
                for (int i = 0; i < PartSpecs.Length; i++)
                    parts[i] = AssetDatabase.LoadAssetAtPath<TuningPart>(PartPath(PartSpecs[i].id));
                return parts;
            }
        }

        public static string PartPath(string id) => $"{PartsFolder}/{id}.asset";

        public static void EnsureAssets()
        {
            var sedan = LoadOrCreate<VehicleDefinition>(SedanPath);
            if (sedan.dataVersion < Version)
            {
                sedan.dataVersion = Version;
                sedan.id = "marlowe_six";
                sedan.make = "Marlowe"; // fictional maker
                sedan.model = "Six";
                sedan.year = 1946;
                sedan.bodyStyle = "Four-door sedan";
                sedan.body = BodySettings.Default;
                sedan.engine = EngineSettings.Default;
                sedan.gearbox = GearboxSettings.Default;
                sedan.brakes = BrakeSettings.Default;
                sedan.steering = SteeringSettings.Default;
                sedan.suspension = SuspensionSettings.Default;
                sedan.tires = TireSettings.Default;
                sedan.damage = DamageSettings.Default;
                EditorUtility.SetDirty(sedan);
            }

            foreach (var spec in PartSpecs)
            {
                var part = LoadOrCreate<TuningPart>(PartPath(spec.id));
                if (part.dataVersion >= Version)
                    continue;
                part.dataVersion = Version;
                part.id = spec.id;
                part.displayName = spec.name;
                part.category = spec.category;
                part.price = spec.price;
                part.description = spec.description;
                part.modifiers = spec.mods(TuningModifiers.None);
                EditorUtility.SetDirty(part);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
