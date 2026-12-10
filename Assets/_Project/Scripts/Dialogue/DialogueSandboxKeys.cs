using System;
using System.Collections.Generic;
using System.Text;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Sandbox-only dialogue keys (DEV-06 plan §5). Not a game system.
    /// <list type="bullet">
    /// <item>F3: the locked sequence H1-01 → H1-03 (Master, TALK).</item>
    /// <item>F4: V2-01 (CHOICE); the answer goes to the readout.</item>
    /// <item>F8: "Elder mode" on / off. On: new combos held (<see cref="CombatDirector.AddComboHold"/>) while P2-01 → P2-02
    /// (TEACH) play, released when they end; then every Tell 1 calls its weapon (<see cref="CombatCallouts"/>) and the
    /// hits2 counters for Parry / Dodge / Strike are armed.</item>
    /// <item>F9: S2-01 with {weapon} / {side} of the last hit taken (Darts: S2-02).</item>
    /// <item>4: L0-04 (Tap:idle10). 5: P7-02 (Tea:wait3).</item>
    /// <item>F10: "Text sounds" level, round 40% → 30% → 20% → 100% (30% chosen; its neighbours to compare); run time only, the
    /// asset keeps its value.</item>
    /// </list>
    /// </summary>
    public sealed class DialogueSandboxKeys : MonoBehaviour
    {
        private static readonly string[] LOCKED_SEQUENCE = { "H1-01", "H1-02", "H1-03" };
        private static readonly string[] ELDER_TEACH = { "P2-01", "P2-02" };
        private const string CHOICE_ID = "V2-01";
        private const string HIT_CALL = "S2-01";
        private const string DARTS_HIT_CALL = "S2-02";
        private const string IDLE_HINT_ID = "L0-04";
        private const string TEA_HINT_ID = "P7-02";

        [SerializeField] private DialogueRunner runner;
        [SerializeField] private DialogueHints hints;
        [SerializeField] private CombatCallouts callouts;
        [SerializeField] private CombatDirector combat;
        [Tooltip("The blips, for F10.")]
        [SerializeField] private TextBlipPlayer blips;

        /// <summary>The F10 levels, in order; after the last comes the first.</summary>
        public static readonly float[] TEXT_SOUNDS_LEVELS = { 0.4f, 0.3f, 0.2f, 1.0f };

        private Func<bool> _hold;
        private bool _teaching;
        private bool _startingTeach;
        private (CombatResponse response, CombatSide side)? _lastHit;

        /// <summary>True while "Elder mode" is on.</summary>
        public bool ElderMode { get; private set; }
        /// <summary>True while Elder mode holds the enemies for its TEACH lines.</summary>
        public bool Teaching => _teaching;
        /// <summary>The last CHOICE answer, e.g. "V2-01 → Not yet" (empty until one).</summary>
        public string LastChoice { get; private set; } = string.Empty;

        private void Awake() => _hold = () => _teaching;

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.ChoiceMade += OnChoice;
                runner.SequenceFinished += OnSequenceFinished;
                runner.SequenceStarted += OnSequenceStarted;
            }
            if (combat != null) combat.PlayerHit += OnPlayerHit;
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.ChoiceMade -= OnChoice;
                runner.SequenceFinished -= OnSequenceFinished;
                runner.SequenceStarted -= OnSequenceStarted;
            }
            if (combat != null)
            {
                combat.PlayerHit -= OnPlayerHit;
                combat.RemoveComboHold(_hold);
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || runner == null) return;
            if (kb.f3Key.wasPressedThisFrame) PlayLockedSequence();
            if (kb.f4Key.wasPressedThisFrame) PlayChoice();
            if (kb.f8Key.wasPressedThisFrame) ToggleElderMode();
            if (kb.f9Key.wasPressedThisFrame) PlayHitCall();
            if (kb.digit4Key.wasPressedThisFrame) Play(IDLE_HINT_ID);
            if (kb.digit5Key.wasPressedThisFrame) Play(TEA_HINT_ID);
            if (kb.f10Key.wasPressedThisFrame) CycleTextSounds();
        }

        /// <summary>F3.</summary>
        public void PlayLockedSequence()
        {
            Debug.Log("[Sandbox] F3: H1-01 → H1-03 (locked).", this);
            runner.PlaySequence(LOCKED_SEQUENCE);
        }

        /// <summary>F4.</summary>
        public void PlayChoice()
        {
            Debug.Log("[Sandbox] F4: V2-01 (CHOICE).", this);
            runner.Play(CHOICE_ID);
        }

        /// <summary>F8: Elder mode on / off.</summary>
        public void ToggleElderMode()
        {
            ElderMode = !ElderMode;
            if (ElderMode)
            {
                Debug.Log("[Sandbox] F8: Elder mode on: enemies wait for P2-01 → P2-02, then every Tell 1 is called.", this);
                if (hints != null) hints.ArmAllHits();
                if (combat != null) combat.AddComboHold(_hold);
                _teaching = true;
                _startingTeach = true;
                try
                {
                    runner.PlaySequence(ELDER_TEACH);
                }
                finally
                {
                    _startingTeach = false;
                }
            }
            else
            {
                Debug.Log("[Sandbox] F8: Elder mode off.", this);
                _teaching = false;
                if (combat != null) combat.RemoveComboHold(_hold);
                if (hints != null) hints.DisarmAllHits();
            }
            if (callouts != null) callouts.enabled = ElderMode;
        }

        /// <summary>F9: the hit callout for the last hit taken.</summary>
        public void PlayHitCall()
        {
            if (!_lastHit.HasValue)
            {
                Debug.Log("[Sandbox] F9: no hit taken yet; let an enemy hit you first.", this);
                return;
            }
            (CombatResponse response, CombatSide side) = _lastHit.Value;
            string id = response == CombatResponse.Strike ? DARTS_HIT_CALL : HIT_CALL;
            Dictionary<string, string> values = runner.Database != null
                ? DialogueVariables.ForAttack(response, side, runner.Database.Vocabulary)
                : null;
            Debug.Log($"[Sandbox] F9: {id} for the last hit ({response}, {side}).", this);
            runner.Play(id, values);
        }

        /// <summary>
        /// The F10 level after <paramref name="current"/>: the next one in <see cref="TEXT_SOUNDS_LEVELS"/>, wrapping round; a
        /// level not in the list goes to the first.
        /// </summary>
        public static float NextTextSoundsLevel(float current)
        {
            for (int i = 0; i < TEXT_SOUNDS_LEVELS.Length; i++)
                if (Mathf.Abs(TEXT_SOUNDS_LEVELS[i] - current) < 0.005f)
                    return TEXT_SOUNDS_LEVELS[(i + 1) % TEXT_SOUNDS_LEVELS.Length];
            return TEXT_SOUNDS_LEVELS[0];
        }

        /// <summary>"Text sounds 30%".</summary>
        public static string TextSoundsLabel(float volume) => $"Text sounds {Mathf.RoundToInt(volume * 100f)}%";

        /// <summary>F10: the next "Text sounds" level, at run time only.</summary>
        public void CycleTextSounds()
        {
            if (blips == null) return;
            blips.TextSoundsOverride = NextTextSoundsLevel(blips.TextSoundsVolume);
            Debug.Log($"[Sandbox] F10: {TextSoundsLabel(blips.TextSoundsVolume)} (not saved in DialogueConfig).", this);
        }

        private void Play(string id)
        {
            Debug.Log($"[Sandbox] {id}.", this);
            runner.Play(id);
        }

        private void OnChoice(DialogueLine line, int index)
        {
            string[] labels = line.ChoiceLabels;
            string answer = index >= 0 && index < labels.Length ? labels[index] : $"#{index}";
            LastChoice = $"{line.Id} → {answer}";
            Debug.Log($"[Sandbox] CHOICE {LastChoice}", this);
        }

        private void OnSequenceStarted(IReadOnlyList<DialogueLine> lines)
        {
            if (_teaching && !_startingTeach) EndTeaching("replaced by another sequence");
        }

        private void OnSequenceFinished()
        {
            if (_teaching) EndTeaching("P2-02 done");
        }

        private void EndTeaching(string why)
        {
            _teaching = false;
            Debug.Log($"[Sandbox] Elder mode: {why}, enemies attack.", this);
        }

        private void OnPlayerHit(JudgementRecord r, int damage)
        {
            if (r.Attack != null) _lastHit = (r.Attack.Spec.CorrectResponse, r.Attack.Side);
        }

        /// <summary>
        /// The readout line, e.g. "Dialogue: H1-02 (TALK, 23/49) LOCKED | CALL: Saber! [RMB] | hits Parry 1/2 Dodge 0/2
        /// Strike 2/2 (answered) | keys: Mouse | Elder: on (teaching)".
        /// </summary>
        public string StatusLine()
        {
            if (runner == null) return "Dialogue: -";
            var sb = new StringBuilder("Dialogue: ");
            double now = runner.Now;
            DialogueSequence s = runner.Sequence;
            if (s.Current != null)
            {
                sb.Append($"{s.Current.Id} ({s.Current.Mode.ToString().ToUpperInvariant()}, {s.VisibleCount(now)}/{s.Current.Text.Length})");
                if (runner.IsLocking) sb.Append(" LOCKED");
                if (s.ShowsChoiceButtons(now)) sb.Append($" choice {s.ChoiceIndex + 1}/{s.Current.ChoiceLabels.Length}");
            }
            else sb.Append("-");
            DialogueLine call = runner.Call.Current;
            sb.Append(" | CALL: ").Append(call != null ? call.Text : "-");
            if (call != null && hints != null && hints.ShowsIcon(call)) sb.Append($" [{hints.IconLabel(call.Hint.Action)}]");
            if (hints != null)
            {
                DialogueHintTracker t = hints.Tracker;
                sb.Append(" | hits");
                foreach (HintAction a in new[] { HintAction.Parry, HintAction.Dodge, HintAction.Strike })
                {
                    sb.Append($" {a} {(t.IsArmed(a) ? $"{t.HitsOf(a)}/{t.RequiredOf(a)}" : "off")}");
                    if (t.IsAnswered(a)) sb.Append(" (answered)");
                }
                sb.Append($" | keys: {hints.CurrentLayout}");
            }
            sb.Append($" | Elder: {(ElderMode ? _teaching ? "on (teaching)" : "on" : "off")}");
            if (blips != null) sb.Append(" | ").Append(TextSoundsLabel(blips.TextSoundsVolume));
            return sb.ToString();
        }
    }
}
