using System.Collections.Generic;
using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Combat
{
    /// <summary>
    /// Sandbox-only readout (DEV-05, DEV-07): logs every judgement with Δ in ms and every Strike that reaches an
    /// enemy, and shows on screen (IMGUI) one line per enemy (health, damage window and time left, Counter used,
    /// revealed), the player's Strike (combo hit, phase, Counter) and the last few events.
    /// F2 arms "force the next judgement to Partial" (<see cref="CombatResolver.ForceNextPartial"/>, S1), shown on
    /// the readout until it is used.
    /// F1 toggles "eyes closed": the readout hides and the world goes black under the HUD and the dialogue (DEV-06 Q10: a
    /// uGUI blackout canvas below them, as in the real game, where the eyes stay closed and text still shows); only an
    /// enemy that is revealed (staggered, GDD 4.1) is drawn on top. Without a blackout canvas the IMGUI black covers
    /// everything as before. DEV-06 adds the dialogue status line and its keys. The console keeps logging. Not the real HUD.
    /// </summary>
    public sealed class CombatDebugReadout : MonoBehaviour
    {
        [SerializeField] private CombatDirector combat;
        [Tooltip("The player's Strike, for the Strike line.")]
        [SerializeField] private PlayerStrike strike;
        [Tooltip("The sandbox enemy keys; their enemies are listed (also when switched off).")]
        [SerializeField] private CombatSandboxKeys enemyKeys;
        [Tooltip("The player's health, for the health line (DEV-08).")]
        [SerializeField] private PlayerHealth health;
        [Tooltip("Optional: the dialogue keys (DEV-06), for the dialogue line.")]
        [OptionalReference]
        [SerializeField] private DialogueSandboxKeys dialogueKeys;
        [Tooltip("Optional: the F1 black, a canvas under the HUD and the dialogue (DEV-06 Q10). Empty: IMGUI black over all.")]
        [OptionalReference]
        [SerializeField] private GameObject blackout;
        [SerializeField] private bool startEyesClosed;
        [SerializeField, Range(1, 20)] private int lines = 8;

        private readonly Queue<string> _history = new Queue<string>();
        private bool _eyesClosed;
        private GUIStyle _style;
        private GUIStyle _dimStyle;

        /// <summary>True while the screen is blacked out.</summary>
        public bool EyesClosed
        {
            get => _eyesClosed;
            set => _eyesClosed = value;
        }

        /// <summary>
        /// One readout line for an enemy, e.g. "Saber Bandit  HP 30/40  STAGGER 0.80 s (Counter used)  REVEALED".
        /// </summary>
        public static string EnemyLine(string name, bool active, int health, int maxHealth, VulnerabilityState state,
            double remaining, bool counterUsed, bool revealed)
        {
            if (!active) return $"{name}  (off)";
            if (health <= 0) return $"{name}  HP 0/{maxHealth}  dead";
            string window;
            switch (state)
            {
                case VulnerabilityState.Staggered:
                    window = $"STAGGER {remaining:0.00} s" + (counterUsed ? " (Counter used)" : " (Counter ready)");
                    break;
                case VulnerabilityState.Opening:
                    window = $"OPEN {remaining:0.00} s";
                    break;
                default:
                    window = "guarding";
                    break;
            }
            return $"{name}  HP {health}/{maxHealth}  {window}" + (revealed ? "  REVEALED" : string.Empty);
        }

        /// <summary>
        /// The attack-turn block (U1), turns of one enemy grouped, e.g. "Turns: [Spear Spear | Saber | Darts Darts] → 3/5"
        /// (3 of the 5 turns given). Empty <paramref name="block"/>: "Turns: own rhythm".
        /// </summary>
        public static string TurnsLine(IReadOnlyList<string> block, int given)
        {
            if (block == null || block.Count == 0) return "Turns: own rhythm";
            var sb = new System.Text.StringBuilder("Turns: [");
            for (int i = 0; i < block.Count; i++)
            {
                if (i > 0) sb.Append(block[i] == block[i - 1] ? " " : " | ");
                sb.Append(block[i]);
            }
            return sb.Append($"] → {given}/{block.Count}").ToString();
        }

        /// <summary>The player's health line, e.g. "Player  HP 60/100  Tea ×1/2  healing" (DEV-08).</summary>
        public static string VitalsLine(int health, int maxHealth, int tea, int maxTea, string state) =>
            $"Player  HP {health}/{maxHealth}  Tea \u00d7{tea}/{maxTea}  {state}";

        private string VitalsLine()
        {
            if (health == null || health.Model == null) return "Player: -";
            PlayerHealthModel m = health.Model;
            return VitalsLine(m.Current, m.Max, m.TeaCharges, m.MaxTeaCharges, health.StateText(health.Now));
        }

        private string TurnsLine()
        {
            AttackTokenScheduler turns = combat != null ? combat.AttackTurns : null;
            if (turns == null) return "Turns: off (own rhythm, may overlap)";
            if (!turns.DecidesTurns) return TurnsLine(null, 0);
            var names = new List<string>(turns.Block.Count);
            foreach (object e in turns.Block) names.Add(e is IStrikeTarget t ? t.DisplayName : e?.ToString());
            return TurnsLine(names, turns.BlockPosition);
        }

        private void Awake() => _eyesClosed = startEyesClosed;

        private void OnEnable()
        {
            if (combat == null) return;
            combat.Judged += OnJudged;
            combat.EnemyStruck += OnStruck;
            combat.EnemyDied += OnDied;
            combat.Noted += Add;
        }

        private void OnDisable()
        {
            if (combat == null) return;
            combat.Judged -= OnJudged;
            combat.EnemyStruck -= OnStruck;
            combat.EnemyDied -= OnDied;
            combat.Noted -= Add;
        }

        private void Update()
        {
            if (blackout != null && blackout.activeSelf != _eyesClosed) blackout.SetActive(_eyesClosed);
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) _eyesClosed = !_eyesClosed;
            if (kb.f2Key.wasPressedThisFrame && combat != null && combat.Resolver != null)
            {
                combat.Resolver.ForceNextPartial = !combat.Resolver.ForceNextPartial;
                Add(combat.Resolver.ForceNextPartial
                    ? "[Debug] F2: the next correct answer is judged Partial"
                    : "[Debug] F2: off");
            }
        }

        private void OnJudged(JudgementRecord r) => Add($"[Combat] {r}");

        private void OnStruck(IStrikeTarget target, StrikeOutcome outcome) => Add(StruckLine(target.DisplayName, outcome));

        private void OnDied(IStrikeTarget target) => Add($"[Combat] {target.DisplayName} is down");

        /// <summary>
        /// Log line of a hit on an enemy: "[Strike] Saber Bandit: 10 dmg in Normal" (or "guarded (0)" on a guarding enemy) for a Strike, "[Damage] Dart Thrower: 15 dmg
        /// (not a Strike), killed" for damage that is not a Strike (the reflected darts, V1).
        /// </summary>
        public static string StruckLine(string name, StrikeOutcome outcome) =>
            $"{(outcome.IsDirect ? "[Damage]" : "[Strike]")} {name}: {outcome}";

        private void Add(string line)
        {
            Debug.Log(line);
            _history.Enqueue(line);
            while (_history.Count > lines) _history.Dequeue();
        }

        private string StrikeLine()
        {
            if (strike == null || strike.Model == null) return "Strike: -";
            StrikeComboModel m = strike.Model;
            if (m.Phase == StrikePhase.Idle) return "Strike: idle";
            StrikeInfo s = m.Current;
            string inv = m.IsInvulnerable ? "  i-frames" : string.Empty;
            return $"Strike: {s}  {m.Phase}{inv}";
        }

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            _dimStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(0.25f, 0.25f, 0.25f) } };

            if (_eyesClosed)
            {
                if (blackout == null)
                {
                    // Texture2D.blackTexture is transparent (alpha 0): tint the opaque white texture instead.
                    Color previous = GUI.color;
                    GUI.color = Color.black;
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = previous;
                }
                DrawRevealedEnemies();
                GUI.Label(new Rect(8, Screen.height - 22, 400, 20), "eyes closed - F1 to open", _dimStyle);
                return;
            }

            int enemyCount = enemyKeys != null ? enemyKeys.Enemies.Length : 0;
            // Below the HUD (top-left, DEV-08).
            GUILayout.BeginArea(new Rect(10, 30 + HudHeight, 1400, 128 + (lines + enemyCount + 6) * 24));
            GUILayout.Label("DEV-06 Combat Sandbox   F1: close eyes   F2: force next Partial   1/2/3: Saber / Spear / Darts " +
                            "on-off   0: respawn all   F5: -20 HP   F6: full HP + Tea   F7: Tea 0   Q: Tea   Δ > 0 = early", _style);
            GUILayout.Label(DialogueKeysTitle, _style);
            GUILayout.Label(VitalsLine(), _style);
            if (dialogueKeys != null)
            {
                GUILayout.Label(dialogueKeys.StatusLine(), _style);
                if (dialogueKeys.LastChoice.Length > 0) GUILayout.Label($"Last CHOICE: {dialogueKeys.LastChoice}", _style);
            }
            if (combat != null && combat.Resolver != null && combat.Resolver.ForceNextPartial)
                GUILayout.Label("F2 ARMED: next correct answer = Partial", _style);
            double now = combat != null && combat.Clock != null ? combat.Clock.Now : 0.0;
            if (enemyKeys != null)
                foreach (RhythmEnemy e in enemyKeys.Enemies)
                    if (e != null) GUILayout.Label(Describe(e, now), _style);
            GUILayout.Label(TurnsLine(), _style);
            GUILayout.Label(StrikeLine(), _style);
            foreach (string l in _history) GUILayout.Label(l, _style);
            GUILayout.EndArea();
        }

        /// <summary>The dialogue keys of the sandbox (DEV-06), second title line.</summary>
        public const string DialogueKeysTitle =
            "Dialogue   F3: locked talk H1-01..03   F4: choice V2-01   F8: Elder mode (TEACH, then CALL per Tell 1, hits2 " +
            "icons)   F9: hit callout S2-01/02   4: Tap hint L0-04   5: Tea hint P7-02   " +
            "E / Enter: advance, hold 1 s: skip read";

        /// <summary>Screen height of the HUD (two rows of 640 × 360 pixels, scaled), so the readout starts under it.</summary>
        private static float HudHeight => 32f * Sightless.UI.HealthBarLayout.PixelScale(Screen.width, Screen.height);

        private static string Describe(RhythmEnemy e, double now)
        {
            // Never enabled yet (switched off since the scene loaded): no health to show.
            if (e.Health == null || e.Vulnerability == null)
                return e.gameObject.activeInHierarchy ? $"{e.name}  starting" : $"{e.name}  (off)";
            EnemyVulnerability v = e.Vulnerability;
            return EnemyLine(e.name, e.gameObject.activeInHierarchy, e.Health.Current, e.Health.Max, v.StateAt(now),
                v.RemainingAt(now), v.CounterUsed, v.IsRevealedAt(now));
        }

        /// <summary>Eyes closed: only revealed (staggered) enemies show, as a white box over their body.</summary>
        private void DrawRevealedEnemies()
        {
            Camera cam = Camera.main;
            if (cam == null || enemyKeys == null || combat == null || combat.Clock == null) return;
            double now = combat.Clock.Now;
            foreach (RhythmEnemy e in enemyKeys.Enemies)
            {
                if (e == null || !e.IsAlive || !e.Vulnerability.IsRevealedAt(now)) continue;
                Vector3 min = cam.WorldToScreenPoint(new Vector3(e.Position.x - e.BodyHalfWidth, e.Position.y, 0f));
                Vector3 max = cam.WorldToScreenPoint(new Vector3(e.Position.x + e.BodyHalfWidth, e.Position.y + e.BodyHeight, 0f));
                // Screen y grows up, GUI y grows down.
                var rect = Rect.MinMaxRect(min.x, Screen.height - max.y, max.x, Screen.height - min.y);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
        }
    }
}
