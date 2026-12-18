using Sightless.Core.Timing;
using Sightless.Settings;
using System;
using System.Collections.Generic;
using Sightless.Core;
using Sightless.Input;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Dialogue
{
    /// <summary>
    /// Plays dialogue in a scene (DEV-06 spec B, C, D): the API level builders call, thin glue around
    /// <see cref="DialogueSequence"/> (the box: TALK / TEACH / CHOICE) and <see cref="CallChannel"/> (CALL lines).
    /// <list type="bullet">
    /// <item><see cref="Play"/>, <see cref="PlaySequence"/>, <see cref="PlayCall"/> by id, with {weapon} / {side} / {cue}
    /// values; a missing value is logged and the text shows it as written.</item>
    /// <item>E / Enter (<see cref="InputReader.InteractPressed"/>) advances the box; holding it 1 s skips lines already read;
    /// A / D or ← / → (Move.x) pick a CHOICE button.</item>
    /// <item>A sequence with a <c>lock = yes</c> line locks every control through <see cref="PlayerHealth.AddControlLock"/>
    /// until it ends (no second lock path). CALLs never lock and never take E.</item>
    /// <item>While <see cref="CapturesInteract"/> is true, E belongs to the dialogue: Shrines and other interactions
    /// (later tasks) must ignore it.</item>
    /// </list>
    /// Time is unscaled (dialogue is UI: pause and hit-stop do not slow it).
    /// </summary>
    [DefaultExecutionOrder(30)] // after input delivery, before PlayerHealth (40) asks whether controls are locked
    [DisallowMultipleComponent]
    public sealed class DialogueRunner : MonoBehaviour
    {
        [SerializeField] private DialogueDatabase database;
        [SerializeField] private DialogueConfig config;
        [SerializeField] private InputReader input;
        [Tooltip("Optional: locking lines lock the player's controls through it.")]
        [OptionalReference]
        [SerializeField] private PlayerHealth health;
        [Tooltip("Optional: the blips.")]
        [OptionalReference]
        [SerializeField] private TextBlipPlayer blips;
        [Tooltip("Move.x past this picks a CHOICE button (A / D, ← / →).")]
        [SerializeField, Range(0.1f, 1f)] private float choiceStickThreshold = 0.5f;

        /// <summary>Lines read this play session (GDD 6.4; saved by DEV-12 later).</summary>
        private static readonly ReadLineSet SessionRead = new ReadLineSet();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => SessionRead.Clear();

        private DialogueSequence _sequence;
        private readonly CallChannel _call = new CallChannel();
        private Func<bool> _lockSource;
        private Func<double> _clock;
        private int _choiceAxis;

        /// <summary>A sequence started (its lines, variables filled).</summary>
        public event Action<IReadOnlyList<DialogueLine>> SequenceStarted;
        /// <summary>A line appeared: every box line as it starts, and every CALL.</summary>
        public event Action<DialogueLine> LineShown;
        /// <summary>
        /// A box line has finished typing out (its last character shown, or revealed by E / Enter), once per line shown
        /// (LD-01 beat 7 times the crack from it).
        /// </summary>
        public event Action<DialogueLine> LineTyped;
        /// <summary>The box sequence ended (the level builder's "go on": e.g. let the enemy attack).</summary>
        public event Action SequenceFinished;
        /// <summary>A CHOICE was answered: the line and the button (0 = first / left).</summary>
        public event Action<DialogueLine, int> ChoiceMade;

        /// <summary>The database lines come from.</summary>
        public DialogueDatabase Database => database;
        /// <summary>The box state (read-only use: the view, the readout).</summary>
        public DialogueSequence Sequence => EnsureSequence();
        /// <summary>The CALL state.</summary>
        public CallChannel Call => _call;
        /// <summary>True while a sequence with a <c>lock = yes</c> line plays: the controls are locked.</summary>
        public bool IsLocking => _sequence != null && _sequence.IsLocking;
        /// <summary>True while a box line is up: E / Enter belongs to the dialogue (spec C).</summary>
        public bool CapturesInteract => _sequence != null && _sequence.CapturesInteract;
        /// <summary>Unscaled now (or the clock set with <see cref="SetClock"/>).</summary>
        public double Now => _clock != null ? _clock() : GamePause.UnscaledNow;
        /// <summary>The tuning in use.</summary>
        public DialogueSettings Settings
        {
            get
            {
                DialogueSettings s = config != null ? config.Settings : DialogueSettings.Default;
                s.charactersPerSecond = GameSettings.Shared.CharactersPerSecond; // Settings: Slow 25 / Normal 40 / Fast 70
                return s;
            }
        }

        private int _lineSerial, _typedSerial;

        /// <summary>Replaces the clock (tests).</summary>
        public void SetClock(Func<double> clock) => _clock = clock;

        private DialogueSequence EnsureSequence()
        {
            if (_sequence != null) return _sequence;
            _sequence = new DialogueSequence(Settings, SessionRead);
            _sequence.LineStarted += (l, i) =>
            {
                _lineSerial++;
                LineShown?.Invoke(l);
            };
            _sequence.Finished += () => SequenceFinished?.Invoke();
            _sequence.ChoiceMade += (l, i) => ChoiceMade?.Invoke(l, i);
            return _sequence;
        }

        private void Awake()
        {
            if (database == null) Debug.LogError("[DialogueRunner] no DialogueDatabase assigned.", this);
            EnsureSequence();
            _lockSource = () => IsLocking;
        }

        private void OnEnable()
        {
            if (input != null) input.InteractPressed += OnInteract;
            if (health != null) health.AddControlLock(_lockSource);
        }

        private void OnDisable()
        {
            if (input != null) input.InteractPressed -= OnInteract;
            if (health != null) health.RemoveControlLock(_lockSource);
        }

        // ---------- API ----------

        /// <summary>
        /// Plays one line by id: a CALL goes to the CALL line, anything else to the box. False when the id is unknown.
        /// </summary>
        public bool Play(string id, IReadOnlyDictionary<string, string> values = null)
        {
            DialogueLine line = Resolve(id, values);
            if (line == null) return false;
            if (line.Mode == DialogueMode.Call) return ShowCall(line);
            return ShowSequence(new[] { line });
        }

        /// <summary>
        /// Plays lines in order in the box, replacing whatever it shows (unknown ids are logged and left out). False when
        /// none is known.
        /// </summary>
        public bool PlaySequence(IReadOnlyList<string> ids, IReadOnlyDictionary<string, string> values = null)
        {
            var lines = new List<DialogueLine>();
            if (ids != null)
                foreach (string id in ids)
                {
                    DialogueLine l = Resolve(id, values);
                    if (l != null) lines.Add(l);
                }
            return lines.Count > 0 && ShowSequence(lines);
        }

        /// <summary>Shows a line as a CALL (whole, one blip, 1.0 s, replaces the CALL shown). False when unknown.</summary>
        public bool PlayCall(string id, IReadOnlyDictionary<string, string> values = null)
        {
            DialogueLine line = Resolve(id, values);
            return line != null && ShowCall(line);
        }

        /// <summary>
        /// Shows an already-built line in the box (a hint repeating a line as TALK without a lock, Q5). Ignored while a
        /// locking sequence plays.
        /// </summary>
        public bool ShowLine(DialogueLine line)
        {
            if (line == null || IsLocking) return false;
            return ShowSequence(new[] { line });
        }

        /// <summary>Answers the CHOICE shown (a button clicked, or the caller for a CHOICE without buttons such as S1-01).</summary>
        public bool Answer(int index) => EnsureSequence().Answer(index, Now);

        /// <summary>Closes the box and the CALL now (the lock ends).</summary>
        public void StopAll()
        {
            EnsureSequence().Stop();
            _call.Clear();
            if (blips != null) blips.StopAll();
        }

        /// <summary>The speaker asset of <paramref name="line"/>, or null.</summary>
        public DialogueSpeaker SpeakerOf(DialogueLine line) =>
            line != null && database != null ? database.Speaker(line.Speaker) : null;

        // ---------- frame ----------

        private void OnInteract()
        {
            if (CapturesInteract) EnsureSequence().PressAdvance(Now);
        }

        private void Update() =>
            Step(Now, input != null && input.InteractHeld, input != null ? input.Move.x : 0f);

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now, bool interactHeld, float moveX)
        {
            DialogueSequence s = EnsureSequence();
            s.Settings = Settings; // live tuning
            _call.Seconds = Settings.callSeconds;

            int axis = moveX > choiceStickThreshold ? 1 : moveX < -choiceStickThreshold ? -1 : 0;
            if (axis != 0 && axis != _choiceAxis) s.MoveChoice(axis, now);
            _choiceAxis = axis;

            DialogueLine before = s.Current;
            if (s.Tick(now, interactHeld) > 0 && before != null) PlayBlip(before);
            _call.Tick(now);
            if (s.IsActive && _typedSerial != _lineSerial && s.IsLineComplete(now))
            {
                _typedSerial = _lineSerial;
                LineTyped?.Invoke(s.Current);
            }
        }

        /// <summary>Presses E / Enter at <paramref name="now"/> (tests; in play the InputReader does it).</summary>
        public void PressAdvance(double now)
        {
            if (CapturesInteract) EnsureSequence().PressAdvance(now);
        }

        private bool ShowSequence(IReadOnlyList<DialogueLine> lines)
        {
            DialogueSequence s = EnsureSequence();
            s.Settings = Settings;
            SequenceStarted?.Invoke(lines);
            s.Play(lines, Now);
            return true;
        }

        private bool ShowCall(DialogueLine line)
        {
            _call.Seconds = Settings.callSeconds;
            int n = _call.Show(line, Now);
            for (int i = 0; i < n; i++) PlayBlip(line);
            LineShown?.Invoke(line);
            return true;
        }

        private void PlayBlip(DialogueLine line)
        {
            if (blips != null) blips.Play(SpeakerOf(line));
        }

        private DialogueLine Resolve(string id, IReadOnlyDictionary<string, string> values)
        {
            if (database == null)
            {
                Debug.LogError($"[DialogueRunner] no database; cannot play '{id}'.", this);
                return null;
            }
            DialogueLine line = database.Get(id);
            if (line == null) return null;
            string text = DialogueVariables.FillOrReport(id, line.Text, values, this);
            return ReferenceEquals(text, line.Text) || text == line.Text ? line : line.WithText(text);
        }
    }
}
