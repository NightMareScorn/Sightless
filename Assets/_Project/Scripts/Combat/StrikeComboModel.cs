using System;

namespace Sightless.Combat
{
    /// <summary>Phase of the Strike in progress.</summary>
    public enum StrikePhase
    {
        /// <summary>No Strike: free to act.</summary>
        Idle = 0,
        /// <summary>Wind-up, cannot hit yet.</summary>
        Startup = 1,
        /// <summary>The blade can hit. Targets are struck on the first Active frame.</summary>
        Active = 2,
        /// <summary>Follow-through. Dodge cancels it.</summary>
        Recovery = 3,
    }

    /// <summary>Result of a Dodge press during a Strike.</summary>
    public enum StrikeDodgeResult
    {
        /// <summary>No Strike in progress: dodge now.</summary>
        Free = 0,
        /// <summary>Recovery was cancelled: dodge now.</summary>
        CancelledRecovery = 1,
        /// <summary>
        /// Pressed in Active: the dodge is held and released at the end of Active
        /// (<see cref="StrikeComboModel.DodgeReleased"/>), skipping Recovery.
        /// </summary>
        Deferred = 2,
        /// <summary>Pressed in Startup: the Strike is cancelled before it can hit (no Active), dodge now.</summary>
        CancelledStartup = 3,
    }

    /// <summary>One Strike that has started.</summary>
    public readonly struct StrikeInfo
    {
        /// <summary>Which Strike.</summary>
        public readonly StrikeKind Kind;
        /// <summary>Ground combo hit 0..2; -1 for Air and Counter.</summary>
        public readonly int ComboIndex;
        /// <summary>Frame data and damage.</summary>
        public readonly StrikeMove Move;
        /// <summary>First Startup frame on the game clock.</summary>
        public readonly double StartTime;
        /// <summary>First Active frame on the game clock.</summary>
        public readonly double ActiveTime;
        /// <summary>True when started on the ground (locks walking and facing until it ends).</summary>
        public readonly bool Grounded;

        /// <summary>Creates the info.</summary>
        public StrikeInfo(StrikeKind kind, int comboIndex, StrikeMove move, double startTime, double activeTime, bool grounded)
        {
            Kind = kind;
            ComboIndex = comboIndex;
            Move = move;
            StartTime = startTime;
            ActiveTime = activeTime;
            Grounded = grounded;
        }

        /// <inheritdoc />
        public override string ToString() =>
            Kind == StrikeKind.Combo ? $"Combo {ComboIndex + 1} {Move}" : $"{Kind} {Move}";
    }

    /// <summary>
    /// The player's Strike as a state machine on the dsp timeline (GDD 2.5), with no Unity state:
    /// <list type="bullet">
    /// <item>Ground: a three-hit combo. A press within <see cref="StrikeFrameData.ComboWindowSeconds"/> after a
    /// hit's Recovery ends goes to the next hit; later, or after hit 3, back to hit 1.</item>
    /// <item>A press during a Strike is buffered (one press) and starts the next move the moment Recovery ends
    /// (user decision Q4: a press does not cancel Recovery).</item>
    /// <item>Air: the single air Strike, no combo.</item>
    /// <item>Counter: chosen instead when, at the start of the move, a target in reach can be countered.
    /// I-frames for the whole move. Usable in the air. The combo restarts at hit 1 after it.</item>
    /// <item>Dodge (GDD 2.5, DEV-07 T1): in Startup it cancels the Strike (no Active, no damage); in Active it waits
    /// for the end of Active; in Recovery it cancels Recovery.</item>
    /// <item>Walking (GDD 2.5, DEV-07 V3): A/D in the Recovery of a Strike started on the ground (combo hit or Counter)
    /// cancels Recovery; like a Dodge it drops the buffered press and the combo restarts at hit 1. Startup and Active
    /// still stand still (<see cref="CancelRecoveryByMove"/>).</item>
    /// <item>No Strike phase ever runs during a roll or air-dash: while <see cref="SetDodging"/> says a dodge is
    /// pending or running, a press is ignored and any move in progress is cancelled.</item>
    /// </list>
    /// Phase changes happen at exact frame times computed from the start, not at the time of the call,
    /// so the result does not depend on the frame rate.
    /// </summary>
    public sealed class StrikeComboModel
    {
        private const double EPSILON = 1e-6;

        private readonly StrikeFrameData _data;
        private double _time = double.NegativeInfinity;

        private StrikeInfo _current;
        private double _activeEnd;
        private double _recoveryEnd;
        private double _lastEndTime = double.NegativeInfinity;

        private bool _buffered;
        private bool _dodgeDeferred;
        private bool _dodging;

        private int _lastComboIndex = -1;
        private double _lastComboEnd = double.NegativeInfinity;

        /// <summary>Creates the model.</summary>
        public StrikeComboModel(StrikeFrameData data) => _data = data ?? throw new ArgumentNullException(nameof(data));

        /// <summary>A move started (Startup).</summary>
        public event Action<StrikeInfo> Started;

        /// <summary>A move reached its first Active frame: strike the targets in reach now.</summary>
        public event Action<StrikeInfo> ActiveStarted;

        /// <summary>A deferred Dodge is released at this time (end of Active): start the roll now.</summary>
        public event Action<double> DodgeReleased;

        /// <summary>The frame data in use.</summary>
        public StrikeFrameData Data => _data;

        /// <summary>Current phase (as of the last <see cref="Tick"/> or <see cref="Press"/>).</summary>
        public StrikePhase Phase { get; private set; } = StrikePhase.Idle;

        /// <summary>The move in progress (valid unless Idle).</summary>
        public StrikeInfo Current => _current;

        /// <summary>True while a press is buffered.</summary>
        public bool HasBufferedPress => _buffered;

        /// <summary>The ground combo hit (0..2) a press would start now if it chains, else 0.</summary>
        public int NextComboIndexAt(double t) =>
            _lastComboIndex >= 0 && _lastComboIndex < StrikeFrameData.COMBO_LENGTH - 1
            && t <= _lastComboEnd + _data.ComboWindowSeconds + EPSILON
                ? _lastComboIndex + 1
                : 0;

        /// <summary>True during the whole Counter move (GDD 2.5: i-frames for the whole move).</summary>
        public bool IsInvulnerable => Phase != StrikePhase.Idle && _current.Kind == StrikeKind.Counter;

        /// <summary>True while a dodge is pending or running: Strike presses are ignored (see <see cref="SetDodging"/>).</summary>
        public bool IsDodging => _dodging;

        /// <summary>True while a Strike started on the ground runs: no walking, no turning.</summary>
        public bool BlocksGroundMovement => Phase != StrikePhase.Idle && _current.Grounded;

        /// <summary>
        /// Strike pressed at <paramref name="t"/>. Starts a move when idle, otherwise buffers one press.
        /// Ignored while a dodge is pending or running (<see cref="IsDodging"/>).
        /// </summary>
        /// <param name="t">Press time on the game clock.</param>
        /// <param name="grounded">Whether the player is on the ground.</param>
        /// <param name="counterAvailable">Whether a target in reach can be countered right now.</param>
        /// <returns>False when the press was ignored because of a dodge.</returns>
        public bool Press(double t, bool grounded, bool counterAvailable)
        {
            t = Math.Max(t, _time);
            Advance(t, grounded, counterAvailable);
            if (_dodging) return false;
            if (Phase == StrikePhase.Idle) Begin(t, grounded, counterAvailable);
            else _buffered = true;
            return true;
        }

        /// <summary>
        /// Tells the model whether a dodge is pending or running at <paramref name="t"/> (from the motor). While it is,
        /// presses are ignored, and a move still in progress is cancelled at <paramref name="t"/> so no Strike phase
        /// runs during a roll. A dodge released or allowed by <see cref="PressDodge"/> sets it at once, before the
        /// motor has started the roll.
        /// </summary>
        public void SetDodging(bool dodging, double t)
        {
            t = Math.Max(t, _time);
            if (dodging)
            {
                while (!_dodgeDeferred && AdvancePhases(t))
                {
                }
                if (Phase != StrikePhase.Idle && !_dodgeDeferred) EndMove(t, cancelled: true);
                _buffered = false;
                _time = Math.Max(_time, t);
            }
            _dodging = dodging;
        }

        /// <summary>
        /// Advances to <paramref name="now"/>, raising phase events at their exact times. A buffered
        /// press starts when Recovery ends, using <paramref name="grounded"/> and
        /// <paramref name="counterAvailable"/> as they are now.
        /// </summary>
        public void Tick(double now, bool grounded, bool counterAvailable) =>
            Advance(Math.Max(now, _time), grounded, counterAvailable);

        /// <summary>
        /// Dodge pressed at <paramref name="t"/>. Cancels Startup or Recovery (the buffered Strike is dropped and the
        /// combo restarts), or defers the Dodge to the end of Active. Unless deferred, <see cref="IsDodging"/> is set.
        /// </summary>
        public StrikeDodgeResult PressDodge(double t)
        {
            t = Math.Max(t, _time);
            while (AdvancePhases(t))
            {
            }
            // A press buffered for a move that would have started before t (no Tick since) gives way to the Dodge.
            if (Phase == StrikePhase.Idle) _buffered = false;
            switch (Phase)
            {
                case StrikePhase.Idle:
                    _dodging = true;
                    return StrikeDodgeResult.Free;
                case StrikePhase.Startup:
                    EndMove(t, cancelled: true);
                    _dodging = true;
                    return StrikeDodgeResult.CancelledStartup;
                case StrikePhase.Recovery:
                    EndMove(t, cancelled: true);
                    _dodging = true;
                    return StrikeDodgeResult.CancelledRecovery;
                default:
                    _dodgeDeferred = true;
                    _buffered = false;
                    return StrikeDodgeResult.Deferred;
            }
        }

        /// <summary>
        /// Walking input (A/D) at <paramref name="t"/> (GDD 2.5, DEV-07 V3). In the Recovery of a Strike started on the
        /// ground (combo hit or Counter) it cancels Recovery: idle at once, the buffered press is dropped and the combo
        /// restarts at hit 1. Returns true when it cancelled. In Startup or Active, in the air, or idle it does nothing:
        /// call it every frame the input is held, and a Strike started while already holding A/D runs Startup and Active,
        /// then ends the moment Recovery begins.
        /// </summary>
        public bool CancelRecoveryByMove(double t)
        {
            t = Math.Max(t, _time);
            while (AdvancePhases(t))
            {
            }
            if (Phase != StrikePhase.Recovery || !_current.Grounded) return false;
            EndMove(t, cancelled: true);
            _time = Math.Max(_time, t);
            return true;
        }

        /// <summary>Back to idle with no history (respawn).</summary>
        public void Reset()
        {
            Phase = StrikePhase.Idle;
            _buffered = false;
            _dodgeDeferred = false;
            _dodging = false;
            _lastComboIndex = -1;
            _lastComboEnd = double.NegativeInfinity;
            _lastEndTime = double.NegativeInfinity;
        }

        private void Advance(double now, bool grounded, bool counterAvailable)
        {
            // Each pass handles at most one phase change, so a long frame walks through every event in order.
            while (true)
            {
                if (AdvancePhases(now)) continue;
                if (Phase == StrikePhase.Idle && _buffered && !_dodging)
                {
                    _buffered = false;
                    Begin(Math.Max(_lastEndTime, _time), grounded, counterAvailable);
                    continue;
                }
                break;
            }
            _time = Math.Max(_time, now);
        }

        /// <summary>Applies the next due phase change, if any. Returns true when one happened.</summary>
        private bool AdvancePhases(double now)
        {
            switch (Phase)
            {
                case StrikePhase.Startup when now >= _current.ActiveTime - EPSILON:
                    Phase = StrikePhase.Active;
                    _time = Math.Max(_time, _current.ActiveTime);
                    ActiveStarted?.Invoke(_current);
                    return true;

                case StrikePhase.Active when now >= _activeEnd - EPSILON:
                    _time = Math.Max(_time, _activeEnd);
                    if (_dodgeDeferred)
                    {
                        EndMove(_activeEnd, cancelled: true);
                        _dodging = true;
                        DodgeReleased?.Invoke(_activeEnd);
                    }
                    else
                    {
                        Phase = StrikePhase.Recovery;
                    }
                    return true;

                case StrikePhase.Recovery when now >= _recoveryEnd - EPSILON:
                    _time = Math.Max(_time, _recoveryEnd);
                    EndMove(_recoveryEnd, cancelled: false);
                    return true;

                default:
                    return false;
            }
        }

        private void Begin(double t, bool grounded, bool counterAvailable)
        {
            StrikeKind kind;
            int comboIndex = -1;
            StrikeMove move;
            if (counterAvailable)
            {
                kind = StrikeKind.Counter;
                move = _data.Counter;
            }
            else if (!grounded)
            {
                kind = StrikeKind.Air;
                move = _data.Air;
            }
            else
            {
                kind = StrikeKind.Combo;
                comboIndex = NextComboIndexAt(t);
                move = _data.Combo(comboIndex);
            }

            double active = t + _data.Seconds(move.StartupFrames);
            _activeEnd = active + _data.Seconds(move.ActiveFrames);
            _recoveryEnd = _activeEnd + _data.Seconds(move.RecoveryFrames);
            _current = new StrikeInfo(kind, comboIndex, move, t, active, grounded);
            Phase = StrikePhase.Startup;
            _time = Math.Max(_time, t);
            Started?.Invoke(_current);
        }

        private void EndMove(double t, bool cancelled)
        {
            Phase = StrikePhase.Idle;
            _dodgeDeferred = false;
            _lastEndTime = t;
            if (cancelled)
            {
                // A Dodge (or walking out of Recovery, V3) breaks the combo and drops a buffered press.
                _buffered = false;
                _lastComboIndex = -1;
                _lastComboEnd = double.NegativeInfinity;
            }
            else if (_current.Kind == StrikeKind.Combo)
            {
                _lastComboIndex = _current.ComboIndex;
                _lastComboEnd = t;
            }
            else
            {
                _lastComboIndex = -1;
                _lastComboEnd = double.NegativeInfinity;
            }
        }
    }
}
