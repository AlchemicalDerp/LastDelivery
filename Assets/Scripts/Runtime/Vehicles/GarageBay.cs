using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// The test track's garage: park a car in the bay and the number keys bolt parts on and off,
    /// P repaints it, L swaps the plates and 0 fixes everything. A stand-in for the chop shop the
    /// story's garage contact runs; prices and time come with the money system.
    /// </summary>
    public sealed class GarageBay : MonoBehaviour
    {
        [SerializeField] PlayerDriver driver;
        [SerializeField] TuningPart[] parts;
        [SerializeField] Vector3 size = new Vector3(6f, 4f, 8f);

        static readonly Color[] Paints =
        {
            new Color(0.035f, 0.035f, 0.04f), // black
            new Color(0.22f, 0.04f, 0.05f), // maroon
            new Color(0.06f, 0.14f, 0.09f), // dark green
            new Color(0.06f, 0.08f, 0.18f), // navy
            new Color(0.62f, 0.58f, 0.48f), // cream
            new Color(0.3f, 0.31f, 0.32f), // grey
        };

        readonly StringBuilder text = new StringBuilder(512);
        int paintIndex;
        System.Random random = new System.Random(48);
        GUIStyle style;

        public System.Collections.Generic.IReadOnlyList<TuningPart> Parts => parts;

        public void Configure(PlayerDriver playerDriver, TuningPart[] tuningParts)
        {
            driver = playerDriver;
            parts = tuningParts;
        }

        /// <summary>The car parked in the bay, if any.</summary>
        public VehicleController Parked
        {
            get
            {
                var bounds = new Bounds(transform.position + Vector3.up * size.y * 0.5f, size);
                foreach (var v in VehicleController.All)
                    if (v != null && bounds.Contains(v.transform.position))
                        return v;
                return null;
            }
        }

        void Update()
        {
            var v = Parked;
            var keyboard = Keyboard.current;
            if (v == null || keyboard == null || v.Tune == null)
                return;
            for (int i = 0; i < parts.Length && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                    v.Tune.Toggle(parts[i]);
            if (keyboard.pKey.wasPressedThisFrame)
            {
                paintIndex = (paintIndex + 1) % Paints.Length;
                v.Tune.Repaint(Paints[paintIndex]);
            }
            if (keyboard.lKey.wasPressedThisFrame)
                v.Tune.SwapPlate(RandomPlate());
            if (keyboard.digit0Key.wasPressedThisFrame && v.Damage != null)
                v.Damage.Repair();
        }

        // TODO(history): check the 1948 New York plate pattern; this is a plausible stand-in.
        string RandomPlate() => $"{random.Next(1, 10)}{(char)('A' + random.Next(0, 26))} {random.Next(1000, 10000)}";

        void OnGUI()
        {
            var v = Parked;
            if (v == null || v.Tune == null)
                return;
            float s = Screen.height / 1080f;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), normal = { textColor = new Color(0.92f, 0.88f, 0.8f) } };
            text.Clear();
            text.AppendLine("GARAGE");
            for (int i = 0; i < parts.Length && i < 9; i++)
            {
                var p = parts[i];
                if (p == null)
                    continue;
                text.AppendFormat("[{0}] {1} {2}  ({3})\n", i + 1, v.Tune.IsInstalled(p) ? "■" : "□", p.displayName, p.category);
            }
            text.AppendLine($"[P] Repaint   [L] New plates ({v.Tune.Plate})   [0] Repair");
            var box = new Rect(Screen.width - 520 * s, 80 * s, 500 * s, (parts.Length + 3) * 22 * s);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(box.x + 10 * s, box.y + 6 * s, box.width - 20 * s, box.height), text.ToString(), style);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
        }
    }
}
