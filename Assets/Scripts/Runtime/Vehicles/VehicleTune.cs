using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.Vehicles
{
    /// <summary>
    /// What the garage has done to this car: installed parts, paint and the plate on the bumper.
    /// The controller rebuilds its handling whenever <see cref="Changed"/> fires.
    /// </summary>
    public sealed class VehicleTune : MonoBehaviour
    {
        [SerializeField] List<TuningPart> installed = new List<TuningPart>();
        [SerializeField] Color paint = new Color(0.035f, 0.035f, 0.04f);
        // TODO(history): the 1948 New York passenger plate format (letters, digits, colours); this is a placeholder.
        [SerializeField] string plate = "2N 4417";
        [SerializeField] Renderer[] paintedPanels;
        [SerializeField] TextMesh[] plateTexts;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        public IReadOnlyList<TuningPart> Installed => installed;
        public Color Paint => paint;
        public string Plate => plate;

        /// <summary>The installed parts' handling changes, for <see cref="TuningRules.Apply"/>.</summary>
        public IEnumerable<TuningModifiers> Modifiers
        {
            get
            {
                foreach (var part in installed)
                    if (part != null)
                        yield return part.modifiers;
            }
        }

        /// <summary>Handling changed: a part went in or came out.</summary>
        public event Action Changed;
        /// <summary>The car looks different: new paint or plates. Witnesses lose track of it.</summary>
        public event Action LooksChanged;

        public void Configure(Renderer[] panels, TextMesh[] plates)
        {
            paintedPanels = panels;
            plateTexts = plates;
        }

        void Start() => ApplyLooks();

        public bool IsInstalled(TuningPart part) => part != null && installed.Contains(part);

        /// <summary>Installs a part, replacing any other part with the same id.</summary>
        public bool Install(TuningPart part)
        {
            if (part == null || installed.Contains(part))
                return false;
            installed.RemoveAll(p => p == null || p.id == part.id);
            installed.Add(part);
            Changed?.Invoke();
            return true;
        }

        public bool Remove(TuningPart part)
        {
            if (part == null || !installed.Remove(part))
                return false;
            Changed?.Invoke();
            return true;
        }

        public bool Toggle(TuningPart part) => IsInstalled(part) ? !Remove(part) : Install(part);

        public void RemoveAll()
        {
            if (installed.Count == 0)
                return;
            installed.Clear();
            Changed?.Invoke();
        }

        public void Repaint(Color color)
        {
            paint = color;
            ApplyLooks();
            LooksChanged?.Invoke();
        }

        public void SwapPlate(string newPlate)
        {
            if (string.IsNullOrWhiteSpace(newPlate) || newPlate == plate)
                return;
            plate = newPlate;
            ApplyLooks();
            LooksChanged?.Invoke();
        }

        void ApplyLooks()
        {
            block ??= new MaterialPropertyBlock();
            if (paintedPanels != null)
                foreach (var r in paintedPanels)
                {
                    if (r == null)
                        continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, paint);
                    r.SetPropertyBlock(block);
                }
            if (plateTexts != null)
                foreach (var t in plateTexts)
                    if (t != null)
                        t.text = plate;
        }
    }
}
