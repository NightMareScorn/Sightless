using Sightless.Core.Timing;
using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Key hints in a scene (GDD 5.2, 2.9; DEV-06 spec E): thin glue that feeds <see cref="DialogueHintTracker"/> and
    /// <see cref="KeyLayoutTracker"/> and asks the runner to show a line again when an idle / wait hint fires.
    /// <list type="bullet">
    /// <item>Real hits (<see cref="CombatDirector.PlayerHit"/>) count for the weapon's hint; a Perfect / Partial with the
    /// right response is a right answer (<see cref="CombatDirector.Judged"/>).</item>
    /// <item>Move input or Jump restart idle timers; Jump, Tap, Tea (<see cref="PlayerHealth.Drank"/>) and the combat keys
    /// end their own hints.</item>
    /// <item>The last Strike / Parry / Dodge / Tap press picks the layout icons are drawn for; labels come from the bindings
    /// (<see cref="KeyLayouts.Label"/>).</item>
    /// </list>
    /// Level builders call <see cref="ArmHits"/> / <see cref="ResetHints"/> at the start of each beat.
    /// </summary>
    [DefaultExecutionOrder(35)]
    [DisallowMultipleComponent]
    public sealed class DialogueHints : MonoBehaviour
    {
        [SerializeField] private DialogueRunner runner;
        [SerializeField] private InputReader input;
        [Tooltip("Optional: hits and right answers for hitsN hints.")]
        [OptionalReference]
        [SerializeField] private CombatDirector combat;
        [Tooltip("Optional: drinking Tea ends Tea hints.")]
        [OptionalReference]
        [SerializeField] private PlayerHealth health;
        [Tooltip("Move input past this counts as moving (idle hints restart).")]
        [SerializeField, Range(0.05f, 1f)] private float moveDeadZone = 0.2f;

        private readonly DialogueHintTracker _tracker = new DialogueHintTracker();
        private readonly KeyLayoutTracker _layout = new KeyLayoutTracker();
        private readonly List<HintRepeat> _repeats = new List<HintRepeat>();
        private bool _replaying;

        /// <summary>The hint rules (readout, tests).</summary>
        public DialogueHintTracker Tracker => _tracker;
        /// <summary>The layout icons are drawn for.</summary>
        public KeyLayout CurrentLayout => _layout.Current;
        /// <summary>The layout tracker (tests).</summary>
        public KeyLayoutTracker Layout => _layout;

        private double Now => runner != null ? runner.Now : GamePause.UnscaledNow;

        private void OnEnable()
        {
            if (runner != null) runner.LineShown += OnLineShown;
            if (input != null)
            {
                input.JumpPressed += OnJump;
                input.LayoutKeyPressed += OnLayoutKey;
            }
            if (combat != null)
            {
                combat.PlayerHit += OnPlayerHit;
                combat.Judged += OnJudged;
            }
            if (health != null) health.Drank += OnDrank;
        }

        private void OnDisable()
        {
            if (runner != null) runner.LineShown -= OnLineShown;
            if (input != null)
            {
                input.JumpPressed -= OnJump;
                input.LayoutKeyPressed -= OnLayoutKey;
            }
            if (combat != null)
            {
                combat.PlayerHit -= OnPlayerHit;
                combat.Judged -= OnJudged;
            }
            if (health != null) health.Drank -= OnDrank;
        }

        // ---------- API for level builders ----------

        /// <summary>Counts hits for <paramref name="action"/> from 0; the icon from the <paramref name="required"/>th.</summary>
        public void ArmHits(HintAction action, int required = 2) => _tracker.ArmHits(action, required);

        /// <summary>Arms Parry, Dodge and Strike (hits2) at once.</summary>
        public void ArmAllHits(int required = 2)
        {
            ArmHits(HintAction.Parry, required);
            ArmHits(HintAction.Dodge, required);
            ArmHits(HintAction.Strike, required);
        }

        /// <summary>Stops counting hits for Parry, Dodge and Strike.</summary>
        public void DisarmAllHits()
        {
            _tracker.DisarmHits(HintAction.Parry);
            _tracker.DisarmHits(HintAction.Dodge);
            _tracker.DisarmHits(HintAction.Strike);
        }

        /// <summary>Every counter back to 0 and every idle / wait timer dropped.</summary>
        public void ResetHints() => _tracker.ResetAll();

        /// <summary>True when <paramref name="line"/> shows its key icon now.</summary>
        public bool ShowsIcon(DialogueLine line) => _tracker.ShowsIcon(line);

        /// <summary>The key label for <paramref name="action"/> in the current layout, e.g. "RMB", "K", "Space".</summary>
        public string IconLabel(HintAction action)
        {
            InputActionLabel(action, out string name);
            return input != null ? KeyLayouts.Label(input.FindAction(name), _layout.Current) : string.Empty;
        }

        /// <summary>The <see cref="InputActionNames"/> name of the action a hint teaches.</summary>
        public static string ActionName(HintAction action)
        {
            InputActionLabel(action, out string name);
            return name;
        }

        private static void InputActionLabel(HintAction action, out string name)
        {
            switch (action)
            {
                case HintAction.Dodge: name = InputActionNames.DODGE; break;
                case HintAction.Strike: name = InputActionNames.STRIKE; break;
                case HintAction.Jump: name = InputActionNames.JUMP; break;
                case HintAction.Tap: name = InputActionNames.TAP; break;
                case HintAction.Tea: name = InputActionNames.TEA; break;
                default: name = InputActionNames.PARRY; break;
            }
        }

        // ---------- events ----------

        private void OnLineShown(DialogueLine line)
        {
            if (!_replaying) _tracker.StartTimer(line, Now);
        }

        private void OnJump(double dsp)
        {
            _tracker.OnIdleBreak(Now);
            _tracker.OnAction(HintAction.Jump);
        }

        private void OnLayoutKey(string actionName, KeyLayout? layout)
        {
            _layout.Note(layout);
            if (actionName == InputActionNames.TAP) _tracker.OnAction(HintAction.Tap);
        }

        private void OnPlayerHit(JudgementRecord r, int damage)
        {
            if (r.Attack != null) _tracker.OnPlayerHit(r.Attack.Spec.CorrectResponse);
        }

        private void OnJudged(JudgementRecord r)
        {
            if (r.Attack == null || !r.Response.HasValue) return;
            if (r.Result != CombatResult.Perfect && r.Result != CombatResult.Partial) return;
            if (r.Response.Value == r.Attack.Spec.CorrectResponse) _tracker.OnCorrectAnswer(r.Response.Value);
        }

        private void OnDrank(DrinkOutcome o) => _tracker.OnAction(HintAction.Tea);

        // ---------- frame ----------

        private void Update()
        {
            if (input != null && input.Move.magnitude > moveDeadZone) _tracker.OnIdleBreak(Now);
            Step(Now);
        }

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now)
        {
            _repeats.Clear();
            _tracker.Tick(now, runner != null && runner.IsLocking, _repeats);
            foreach (HintRepeat r in _repeats) Repeat(r);
        }

        private void Repeat(in HintRepeat r)
        {
            if (runner == null || runner.Database == null) return;
            DialogueLine shown = runner.Sequence.Current;
            if (shown != null && shown.Id == r.LineId) return; // still up: the icon appears next to it
            if (!runner.Database.TryGet(r.LineId, out DialogueLine line)) return;
            _replaying = true;
            try
            {
                runner.ShowLine(line.AsUnlocked(DialogueMode.Talk));
            }
            finally
            {
                _replaying = false;
            }
        }
    }
}
