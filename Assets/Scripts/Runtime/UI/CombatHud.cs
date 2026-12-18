using LastDelivery.Combat;
using LastDelivery.Game;
using LastDelivery.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDelivery.UI
{
    /// <summary>
    /// Placeholder combat HUD drawn with IMGUI: health with the regeneration cap, ammo and reload,
    /// a spread-sized crosshair, hit markers, the interact prompt, the fear meter, subtitles, the
    /// objective and the end-of-fight panel. The period-styled HUD replaces it in Milestone 7.
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField] PlayerCombat combat;
        [SerializeField] CombatRoomDirector director;
        [SerializeField] bool showControls = true;

        Camera cam;
        Texture2D white;
        GUIStyle label, small, big, subtitle;
        float hitMarkerUntil;
        bool hitMarkerKill;
        float damageFlash;
        float lastScale = -1f;

        void Start()
        {
            cam = Camera.main;
            white = Texture2D.whiteTexture;
            if (combat != null)
            {
                combat.ShotLanded += OnShot;
                if (combat.Controller.Damageable != null)
                    combat.Controller.Damageable.Damaged += info => damageFlash = Mathf.Min(0.6f, damageFlash + info.amount / 40f);
            }
        }

        void OnDestroy()
        {
            if (combat != null)
                combat.ShotLanded -= OnShot;
        }

        void OnShot(ShotResult shot)
        {
            if (shot.target == null)
                return;
            hitMarkerUntil = Time.time + (shot.killed ? 0.3f : 0.15f);
            hitMarkerKill = shot.killed;
        }

        void Update()
        {
            damageFlash = Mathf.Max(0f, damageFlash - Time.deltaTime * 0.8f);
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
                showControls = !showControls;
        }

        void Styles(float scale)
        {
            if (Mathf.Approximately(scale, lastScale))
                return;
            lastScale = scale;
            label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold };
            label.normal.textColor = new Color(0.92f, 0.88f, 0.8f);
            small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(14 * scale), fontStyle = FontStyle.Normal };
            big = new GUIStyle(label) { fontSize = Mathf.RoundToInt(40 * scale), alignment = TextAnchor.MiddleCenter };
            subtitle = new GUIStyle(label) { fontSize = Mathf.RoundToInt(22 * scale), alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }

        void OnGUI()
        {
            if (combat == null)
                return;
            // At the wheel the driving HUD takes over.
            if (combat.TryGetComponent(out Vehicles.PlayerDriver driver) && driver.IsDriving)
                return;
            float s = Screen.height / 1080f;
            Styles(s);
            var enzo = combat.Controller;

            if (damageFlash > 0f)
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.5f, 0f, 0f, damageFlash * 0.5f));

            DrawHealth(enzo, s);
            DrawWeapon(s);
            DrawCrosshair(enzo, s);
            DrawFear(s);
            DrawPrompt(s);
            DrawSubtitles(s);
            DrawDirector(s);
            if (showControls)
                DrawControls(s);
        }

        void DrawHealth(EnzoController enzo, float s)
        {
            var d = enzo.Damageable;
            if (d == null)
                return;
            var r = new Rect(40 * s, Screen.height - 70 * s, 320 * s, 18 * s);
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            var h = d.Health;
            Fill(new Rect(r.x, r.y, r.width * h.Fraction, r.height),
                h.Fraction > 0.3f ? new Color(0.78f, 0.74f, 0.66f) : new Color(0.75f, 0.12f, 0.1f));
            // The cap health regenerates to; first aid restores the rest.
            float cap = h.Max > 0f ? h.RegenCap / h.Max : 0f;
            Fill(new Rect(r.x + r.width * cap - 1f, r.y - 3 * s, 2f, r.height + 6 * s), new Color(1f, 1f, 1f, 0.8f));
            GUI.Label(new Rect(r.x, r.y - 26 * s, 400 * s, 24 * s),
                h.Current < h.RegenCap - 0.5f || h.Current >= h.Max - 0.5f ? "Health" : "Health — find a first aid kit", small);
        }

        void DrawWeapon(float s)
        {
            var w = combat.Current;
            var r = new Rect(Screen.width - 360 * s, Screen.height - 96 * s, 320 * s, 80 * s);
            if (w == null)
            {
                GUI.Label(r, "Holstered  [H / right mouse]", small);
                return;
            }
            GUI.Label(new Rect(r.x, r.y, r.width, 28 * s), w.Definition.displayName, label);
            string ammo = $"{w.Loaded} / {w.Reserve}";
            if (w.IsReloading)
                ammo += "   reloading";
            else if (w.IsEmpty)
                ammo += "   [R] reload";
            GUI.Label(new Rect(r.x, r.y + 28 * s, r.width, 28 * s), ammo, label);
            if (w.IsReloading)
            {
                var bar = new Rect(r.x, r.y + 60 * s, 200 * s, 6 * s);
                Fill(bar, new Color(0f, 0f, 0f, 0.6f));
                Fill(new Rect(bar.x, bar.y, bar.width * w.ReloadProgress, bar.height), new Color(0.9f, 0.85f, 0.7f));
            }
        }

        void DrawCrosshair(EnzoController enzo, float s)
        {
            var w = combat.Current;
            if (w == null || cam == null || enzo.State == EnzoState.Dead)
                return;
            ShotStance stance = enzo.IsAiming ? ShotStance.Aimed : enzo.CanBlindFire ? ShotStance.BlindFire : ShotStance.Hip;
            float spread = w.SpreadDeg(stance, enzo.IsMoving);
            float pixels = Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f;
            pixels = Mathf.Max(pixels, 4f * s);
            var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            bool blocked = enzo.IsAiming && !enzo.CanShootAimed;
            Color color = blocked ? new Color(1f, 1f, 1f, 0.25f) : new Color(1f, 1f, 1f, enzo.IsAiming ? 0.9f : 0.5f);
            float len = 8f * s, t = Mathf.Max(1f, 2f * s);
            Fill(new Rect(c.x - pixels - len, c.y - t * 0.5f, len, t), color);
            Fill(new Rect(c.x + pixels, c.y - t * 0.5f, len, t), color);
            Fill(new Rect(c.x - t * 0.5f, c.y - pixels - len, t, len), color);
            Fill(new Rect(c.x - t * 0.5f, c.y + pixels, t, len), color);
            Fill(new Rect(c.x - t * 0.5f, c.y - t * 0.5f, t, t), color);

            if (Time.time < hitMarkerUntil)
            {
                Color hit = hitMarkerKill ? new Color(0.9f, 0.15f, 0.1f) : Color.white;
                var m = GUI.matrix;
                for (int i = 0; i < 4; i++)
                {
                    GUIUtility.RotateAroundPivot(45f + 90f * i, c);
                    Fill(new Rect(c.x - t * 0.5f, c.y - 18f * s, t * 1.5f, 9f * s), hit);
                    GUI.matrix = m;
                }
            }
            if (blocked)
                GUI.Label(new Rect(c.x + 20 * s, c.y + 10 * s, 400 * s, 24 * s), "No shot from here: move to an edge", small);
        }

        void DrawFear(float s)
        {
            var target = combat.IntimidationTarget;
            if (target == null || cam == null)
                return;
            Vector3 p = cam.WorldToScreenPoint(target.MeterAnchor.position);
            if (p.z <= 0f)
                return;
            var r = new Rect(p.x - 60 * s, Screen.height - p.y - 30 * s, 120 * s, 10 * s);
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(r.x, r.y, r.width * target.Fear.Value, r.height), new Color(0.85f, 0.65f, 0.2f));
            GUI.Label(new Rect(r.x, r.y - 24 * s, 300 * s, 22 * s), target.Fear.HasComplied ? "Gave in" : "Intimidating", small);
        }

        void DrawPrompt(float s)
        {
            if (!string.IsNullOrEmpty(combat.InteractPrompt))
                GUI.Label(new Rect(Screen.width * 0.5f + 40 * s, Screen.height * 0.5f + 40 * s, 400 * s, 26 * s),
                    $"[E] {combat.InteractPrompt}", label);
            if (Time.time - combat.PickupTime < 2.5f)
                GUI.Label(new Rect(Screen.width - 360 * s, Screen.height - 130 * s, 340 * s, 26 * s), combat.PickupMessage, small);
        }

        void DrawSubtitles(float s)
        {
            if (!Subtitles.TryGetCurrent(out var line))
                return;
            var r = new Rect(Screen.width * 0.2f, Screen.height - 170 * s, Screen.width * 0.6f, 60 * s);
            GUI.Label(r, $"<color=#d9b26a>{line.speaker}:</color> {line.text}", subtitle);
        }

        void DrawDirector(float s)
        {
            if (director == null)
                return;
            GUI.Label(new Rect(40 * s, 30 * s, 700 * s, 28 * s), director.Objective, label);
            if (director.Phase == RoomPhase.Fighting)
                GUI.Label(new Rect(40 * s, 58 * s, 400 * s, 24 * s), $"{director.FightSeconds:F0} s", small);
            if (director.Phase != RoomPhase.Won && director.Phase != RoomPhase.Lost)
                return;

            var panel = new Rect(Screen.width * 0.5f - 300 * s, Screen.height * 0.5f - 150 * s, 600 * s, 300 * s);
            Fill(panel, new Color(0f, 0f, 0f, 0.75f));
            GUI.Label(new Rect(panel.x, panel.y + 20 * s, panel.width, 50 * s),
                director.Phase == RoomPhase.Won ? "Room clear" : "Enzo is down", big);
            float accuracy = combat.ShotsFired > 0 ? 100f * combat.ShotsHit / combat.ShotsFired : 0f;
            string stats = $"Time {director.FightSeconds:F1} s\n" +
                           $"Shots {combat.ShotsFired}, hits {combat.ShotsHit} ({accuracy:F0}%)\n" +
                           $"Kills {combat.Kills}, headshots {director.Headshots}\n" +
                           $"Damage taken {director.DamageTaken:F0}" +
                           (director.OwnerPaid ? "\nThe owner paid up" : "");
            GUI.Label(new Rect(panel.x + 60 * s, panel.y + 90 * s, panel.width - 120 * s, 140 * s), stats, label);
            GUI.Label(new Rect(panel.x, panel.y + 250 * s, panel.width, 30 * s), "Enter to play again", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        }

        void DrawControls(float s)
        {
            const string text =
                "WASD move   Shift sprint   C crouch   Q cover (again to leave)\n" +
                "Right mouse aim   Left mouse fire (blind fire from cover)   R reload\n" +
                "Scroll switch gun   H holster   V punch   Shift+V shove\n" +
                "E grab / let go / first aid / pick up   Aim at someone to intimidate\n" +
                "F5 restart   F10 next test scene   F9 quality   F3 frame stats   F1 hide this";
            var r = new Rect(Screen.width - 700 * s, 24 * s, 680 * s, 110 * s);
            Fill(r, new Color(0f, 0f, 0f, 0.45f));
            GUI.Label(new Rect(r.x + 10 * s, r.y + 6 * s, r.width - 20 * s, r.height), text, small);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        public void Configure(PlayerCombat playerCombat, CombatRoomDirector roomDirector)
        {
            combat = playerCombat;
            director = roomDirector;
        }
    }
}
