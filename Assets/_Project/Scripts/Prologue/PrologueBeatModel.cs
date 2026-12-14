using System;
using System.Collections.Generic;
using Sightless.CameraRig;
using Sightless.Core.Timing;
using Sightless.Dialogue;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// The Prologue's eight beats (GDD 5.2, 7.3; LD-01 spec E, F, I) as plain C# on the shared game clock: it takes what
    /// happened (feet position, a sequence ended, a Tell 1, a Stagger, a Counter, a death, a hit, an early press,
    /// reflected darts, health, a drink, the player's death and respawn, time) and answers with
    /// <see cref="PrologueCommand"/>s the director carries out. It knows nothing of Unity objects.
    /// <list type="number">
    /// <item>Yard: bell, [P1-01, P1-02] (locking), P1-03 once on the edge of roof A. Ends at x 58.</item>
    /// <item>Arena A: locks at x 60 (walls, camera, Elder at the left wall); the Saber appears at the right edge and runs in
    /// (<see cref="PrologueCommandKind.EnemyEnter"/>, held: no turns, no combos, cannot be hit) until it stands 1.5 u from
    /// the Disciple; then its Tell 1 once without attacking, TEACH [P2-01, P2-02], 0.5 s, the fight. P2-04 at the first hit, P2-05 at the
    /// first early press (once each). The first Stagger moves to beat 3 at once with P3-01.</item>
    /// <item>P3-01 every Stagger, P3-02 once when a Stagger ends with no Counter, [P3-03] when the Saber dies; when it ends
    /// beat 4 starts with the walls still on.</item>
    /// <item>Still arena A: the Spearman runs in the same way and stops 2.5 u away, never right of x 73 (room once kept for
    /// the old Perfect Dodge pull); its Tell 1 once, TEACH [P4-01, P4-02], P4-04 once at its first Stagger; arena A opens
    /// when it dies. If the Disciple stands right of x 70.5 (the Saber: 75) when an enemy is due, the controls lock and it
    /// walks to x 68 first (<see cref="PrologueCommandKind.DiscipleMove"/>, plan Q-F2).</item>
    /// <item>Arena C (x 88): the Dart Thrower, TEACH [P5-01, P5-02], P5-04 once at the first reflected darts; opens when it
    /// dies.</item>
    /// <item>Arena D locks at x 118; at x 124 the weapon CALLs stop, the left bandit appears and fights, the right one appears
    /// held, the Elder runs to 157, [P6-01] with combos held. P6-02 / P6-04 at each Tell 1 of the left / right bandit. The
    /// left one dies: [P6-03], the Elder pushed back, the right one joins. Both dead: the arena opens, the CALLs return.</item>
    /// <item>Hall (x 138), a scripted scene (fix 1 D): walls, camera, controls locked, Tea back to 2. The Elder walks ahead to
    /// x 147 (between the beams) and turns back, the Disciple walks to 144, [P7-01]. t0 = the later of "P7-01 typed out +
    /// 0.4 s" and "the Elder at 147 + 0.2 s": the crack above the Elder, P7-01 cut short; t0 + 0.3 dust; t0 + 0.3 → 0.7 the
    /// Disciple rushes to 147 and the Elder is pushed 2.5 u right; t0 + 1.0 the beam: health 30, Tea 2, hit sounds, Hit
    /// shake, the Disciple kneels, [P7-05, P7-02]; t0 + 1.8 the controls come back. A drink after the beam: [P7-04] (over
    /// P7-02); when it ends the hall opens. (P7-03 once, at the first time health is at or under 40% in beats 2–6 before
    /// any drink.)</item>
    /// <item>Gate (x 162): controls locked to the end, flute, the Sect Leader, [P8-01, P8-02], the cut, the Elder falls,
    /// [P8-03], the Disciple falls and the screen fades, [P8-04, P8-05] (no lock), then <see cref="PrologueCommandKind.End"/>.</item>
    /// </list>
    /// A death (beats 2–6) respawns at the beat's point (<see cref="RespawnPoint"/>, <see cref="PrologueRespawn"/>); after it,
    /// the beat's enemies are reset (the Saber / Spearman run in again) and the Elder calls P0-01; no TEACH, no preview, and
    /// lines said once stay said.
    /// <see cref="JumpTo"/> starts any beat with the earlier ones done (debug keys Shift + 1…8).
    /// </summary>
    public sealed class PrologueBeatModel
    {
        /// <summary>Sequence keys reported back by the director.</summary>
        public const string KEY_YARD = "P1", KEY_TEACH_SABER = "TEACH-2", KEY_SABER_DEAD = "P3-03",
            KEY_TEACH_SPEAR = "TEACH-4", KEY_TEACH_DARTS = "TEACH-5", KEY_TWO_BANDITS = "P6-01", KEY_GOT_PAST = "P6-03",
            KEY_ROOF_LEAD = "P7-01", KEY_ROOF = "P7", KEY_DEEP_WOUNDS = "P7-03", KEY_BETTER = "P7-04", KEY_FLUTE = "P8-A", KEY_LIVE = "P8-03",
            KEY_BLACK = "P8-B";

        private readonly IGameClock _clock;
        private readonly List<PrologueCommand> _out = new List<PrologueCommand>();
        private readonly HashSet<string> _said = new HashSet<string>(StringComparer.Ordinal);

        private bool _started;
        private bool _engaged;
        private bool _dying;
        private bool _drankEver;

        private string _teachKey;              // the TEACH-like sequence that holds combos until it ends
        private string[] _teachLines;
        private double _teachAt = double.NaN;  // TEACH starts (after the preview)
        private string _teachPlaying;
        private double _releaseAt = double.NaN; // combo hold off

        private bool _saberDead;
        private bool _staggered;
        private bool _counterInStagger;

        private bool _banditsIn;
        private bool _leftDead;
        private bool _rightDead;

        private double _leadTypedAt = double.NaN;   // P7-01 typed out
        private double _elderLeadAt = double.NaN;   // the Elder stood at its spot
        private double _crackAt = double.NaN;
        private bool _cracked;
        private double _dustAt = double.NaN, _pushAt = double.NaN, _pushHitAt = double.NaN;
        private double _beamDropAt = double.NaN, _beamAt = double.NaN, _standAt = double.NaN;
        private bool _beamFell;
        private bool _drankAfterBeam;

        private float _feetX;
        private double _wallNagAt = double.NaN;
        private PrologueEnemy? _entering;      // running into arena A (held)
        private bool _enterTeach;              // its Tell 1 once + TEACH on arrival (first meeting)
        private bool _walkingToCentre;         // the Disciple walks to arena A's centre first (controls locked)

        private bool _gateStarted;
        private double _slashAt = double.NaN;
        private double _liveAt = double.NaN;
        private double _blackAt = double.NaN;

        /// <summary>Creates a model before beat 1 (call <see cref="Start"/>).</summary>
        public PrologueBeatModel(IGameClock clock, PrologueSettings settings, PrologueLayout layout)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Settings = settings;
            Layout = layout;
        }

        /// <summary>Tuning (may change live).</summary>
        public PrologueSettings Settings { get; set; }
        /// <summary>Positions.</summary>
        public PrologueLayout Layout { get; }
        /// <summary>The beat being played, 1…8.</summary>
        public int Beat { get; private set; } = 1;
        /// <summary>True once the beat's section has locked / started (beats 2–8).</summary>
        public bool Engaged => _engaged;
        /// <summary>True after P8-05 (spec G).</summary>
        public bool IsFinished { get; private set; }
        /// <summary>The arena whose walls are on, or null.</summary>
        public PrologueArena? LockedArena { get; private set; }
        /// <summary>True while the model holds new combos (before a TEACH ends, during P6-01).</summary>
        public bool HoldsCombos { get; private set; }
        /// <summary>The respawn point of the beat being played (asked at the moment of death).</summary>
        public Vector2 RespawnPoint => Layout.RespawnPoint(Beat);
        /// <summary>True when a line said once (P1-03, P2-04, P2-05, P3-02, P4-04, P5-04, P7-03) has been said.</summary>
        public bool HasSaid(string id) => _said.Contains(id);

        private double Now => _clock.Now;

        /// <summary>Moves the commands produced so far into <paramref name="into"/>; returns how many.</summary>
        public int Drain(List<PrologueCommand> into)
        {
            int n = _out.Count;
            into?.AddRange(_out);
            _out.Clear();
            return n;
        }

        /// <summary>What the current beat waits for (debug readout).</summary>
        public string Waiting
        {
            get
            {
                if (IsFinished) return "done";
                if (_dying) return "respawn";
                switch (Beat)
                {
                    case 1: return $"feet x ≥ {Layout.yardEndX:0}";
                    case 2:
                        if (!_engaged) return $"feet x ≥ {Layout.LockX(PrologueArena.A):0}";
                        return EnterWaiting() ?? TeachWaiting() ?? "first Saber Stagger";
                    case 3: return _saberDead ? "P3-03 to end" : EnterWaiting() ?? "Saber dead";
                    case 4: return EnterWaiting() ?? TeachWaiting() ?? "Spearman dead";
                    case 5: return !_engaged ? $"feet x ≥ {Layout.LockX(PrologueArena.C):0}" : TeachWaiting() ?? "Dart Thrower dead";
                    case 6:
                        if (!_engaged) return $"feet x ≥ {Layout.LockX(PrologueArena.D):0}";
                        if (!_banditsIn) return $"feet x ≥ {Layout.banditsX:0}";
                        return TeachWaiting() ?? (_leftDead ? "right bandit dead" : "left bandit dead");
                    case 7:
                        if (!_engaged) return $"feet x ≥ {Layout.LockX(PrologueArena.Hall):0}";
                        if (!_cracked)
                            return double.IsNaN(_leadTypedAt) ? "P7-01 typed out"
                                : double.IsNaN(_elderLeadAt) ? "the Elder at its spot" : "the crack";
                        if (!_beamFell) return "the beam";
                        if (!double.IsNaN(_standAt)) return "the Disciple stands";
                        return _drankAfterBeam ? "P7-04 to end" : "a drink of Tea";
                    default:
                        if (!_gateStarted) return $"feet x ≥ {Layout.gateX:0}";
                        return "the last scene";
                }
            }
        }

        private string EnterWaiting()
        {
            if (_walkingToCentre) return "the Disciple walks to the centre";
            return _entering.HasValue ? $"{_entering.Value} running in" : null;
        }

        private string TeachWaiting()
        {
            if (!double.IsNaN(_teachAt)) return "Tell 1 preview";
            if (_teachPlaying != null) return $"{_teachPlaying} to end";
            if (!double.IsNaN(_releaseAt)) return "pause before the fight";
            return null;
        }

        // ---------- beat 1 ----------

        /// <summary>Opens the scene: beat 1.</summary>
        public void Start()
        {
            _started = true;
            Beat = 1;
            _engaged = false;
            foreach (PrologueEnemy e in PrologueEnums.AllEnemies)
            {
                _out.Add(PrologueCommand.EnemyHeld(e, true));
                if (PrologueEnums.AppearsLater(e)) _out.Add(PrologueCommand.EnemyShow(e, false));
            }
            _out.Add(PrologueCommand.Callouts(true));
            _out.Add(PrologueCommand.Play(PrologueSound.Bell));
            _out.Add(PrologueCommand.ElderFollow());
            _out.Add(PrologueCommand.Sequence(KEY_YARD, false, "P1-01", "P1-02"));
        }

        // ---------- inputs ----------

        /// <summary>The Disciple's feet this frame.</summary>
        public void OnFeet(Vector2 feet, bool grounded)
        {
            _feetX = feet.x;
            if (!_started || IsFinished || _dying) return;
            for (int guard = 0; guard < 8; guard++)
            {
                int beat = Beat;
                bool engaged = _engaged;
                StepFeet(feet, grounded);
                if (beat == Beat && engaged == _engaged) break;
            }
        }

        private void StepFeet(Vector2 feet, bool grounded)
        {
            float x = feet.x;
            switch (Beat)
            {
                case 1:
                    if (grounded && Mathf.Abs(feet.y - Layout.roofAFeetY) < 0.25f && x >= Layout.roofAEdgeRange.x
                        && x < Layout.roofAEdgeRange.y)
                        CallOnce("P1-03");
                    if (x >= Layout.yardEndX) Beat = 2;
                    break;
                case 2:
                    if (!_engaged && x >= Layout.LockX(PrologueArena.A))
                    {
                        Lock(PrologueArena.A);
                        _out.Add(PrologueCommand.ElderHold(Layout.ElderWaitX(PrologueArena.A)));
                        Enter(PrologueEnemy.Saber, true);
                    }
                    break;
                case 5:
                    if (!_engaged && x >= Layout.LockX(PrologueArena.C))
                        EngageTeachArena(PrologueArena.C, PrologueEnemy.DartThrower, HintAction.Parry, KEY_TEACH_DARTS,
                            "P5-01", "P5-02");
                    break;
                case 6:
                    if (!_engaged && x >= Layout.LockX(PrologueArena.D))
                    {
                        Lock(PrologueArena.D);
                        _out.Add(PrologueCommand.ElderHold(Layout.ElderWaitX(PrologueArena.D)));
                    }
                    if (_engaged && !_banditsIn && x >= Layout.banditsX) BanditsIn();
                    break;
                case 7:
                    if (!_engaged && x >= Layout.LockX(PrologueArena.Hall)) HallIn();
                    break;
                case 8:
                    if (!_gateStarted && x >= Layout.gateX) GateIn();
                    break;
            }
        }

        /// <summary>A box sequence the director played (key from <see cref="PrologueCommand.Key"/>) ended or was replaced.</summary>
        public void OnSequenceFinished(string key)
        {
            if (!_started || key == null) return;
            if (key == _teachPlaying)
            {
                _teachPlaying = null;
                _releaseAt = Now + Settings.teachToFightSeconds;
                if (Settings.teachToFightSeconds <= 0f) Tick();
            }
            switch (key)
            {
                case KEY_SABER_DEAD when Beat == 3 && _saberDead:
                    SpearmanIn();
                    break;
                case KEY_ROOF_LEAD when Beat == 7 && !_cracked && double.IsNaN(_leadTypedAt):
                    // Ended without a typed-out report (nothing shown, or skipped): never wait for it.
                    _leadTypedAt = Now;
                    ScheduleCrack();
                    break;
                case KEY_BETTER when Beat == 7 && _drankAfterBeam:
                    Open(PrologueArena.Hall, 8);
                    break;
                case KEY_FLUTE when Beat == 8:
                    _slashAt = Now + Settings.slashDelaySeconds;
                    break;
                case KEY_LIVE when Beat == 8:
                    _out.Add(PrologueCommand.DiscipleFall());
                    _out.Add(PrologueCommand.FadeToBlack(Settings.fadeSeconds));
                    _blackAt = Now + Settings.fadeSeconds + Settings.blackToTextSeconds;
                    break;
                case KEY_BLACK when Beat == 8 && !IsFinished:
                    IsFinished = true;
                    _out.Add(PrologueCommand.End());
                    break;
            }
        }

        /// <summary>A box line finished typing out (<c>DialogueRunner.LineTyped</c>): P7-01 sets the crack's clock.</summary>
        public void OnLineTyped(string id)
        {
            if (Beat != 7 || !_engaged || _cracked || id != "P7-01" || !double.IsNaN(_leadTypedAt)) return;
            _leadTypedAt = Now;
            ScheduleCrack();
        }

        /// <summary>The Elder reached its spot in the hall (<see cref="PrologueCommandKind.ElderLead"/>) and turned back.</summary>
        public void OnElderLeadArrived()
        {
            if (Beat != 7 || !_engaged || _cracked || !double.IsNaN(_elderLeadAt)) return;
            _elderLeadAt = Now;
            ScheduleCrack();
        }

        private void ScheduleCrack()
        {
            if (double.IsNaN(_leadTypedAt) || double.IsNaN(_elderLeadAt) || !double.IsNaN(_crackAt)) return;
            _crackAt = System.Math.Max(_leadTypedAt + Settings.crackAfterTypedSeconds, _elderLeadAt + Settings.elderTurnSeconds);
        }

        /// <summary>Beat 7 at x 138: the hall locks with the controls, the Elder leads, the Disciple walks up, P7-01.</summary>
        private void HallIn()
        {
            Lock(PrologueArena.Hall);
            _out.Add(PrologueCommand.LockControls(true));
            _out.Add(PrologueCommand.RefillTea(Settings.teaCharges));
            _out.Add(PrologueCommand.ElderLead(Layout.elderLeadX, Settings.elderLeadSpeed));
            _out.Add(PrologueCommand.DiscipleMove(Layout.discipleStopX, Settings.discipleWalkSpeed, true));
            _out.Add(PrologueCommand.Sequence(KEY_ROOF_LEAD, false, "P7-01"));
        }

        /// <summary>The Elder's line when the Disciple pushes into a locked arena's wall (fix 1 B).</summary>
        public const string CALL_WALL = "P0-02";

        /// <summary>
        /// The Disciple pushes into a wall of <paramref name="arena"/> (touching it and holding toward it, on the ground or in
        /// the air). While that arena is locked and an enemy in it lives, the Elder calls P0-02, at most every
        /// <see cref="PrologueSettings.wallNagIntervalSeconds"/>; not while <paramref name="boxOpen"/> (a box line is up),
        /// not in the hall.
        /// </summary>
        public void OnPushingWall(PrologueArena arena, bool boxOpen)
        {
            if (!_started || IsFinished || _dying || boxOpen) return;
            if (arena == PrologueArena.Hall || LockedArena != arena) return;
            if (Beat == 3 && _saberDead) return; // P3-03: nobody left until the Spearman comes
            if (!double.IsNaN(_wallNagAt) && Now < _wallNagAt + Settings.wallNagIntervalSeconds) return;
            _wallNagAt = Now;
            _out.Add(PrologueCommand.Call(CALL_WALL));
        }

        /// <summary>An enemy running into arena A (<see cref="PrologueCommandKind.EnemyEnter"/>) stands where it should.</summary>
        public void OnEntranceArrived(PrologueEnemy enemy)
        {
            if (_entering != enemy || _dying) return;
            _entering = null;
            if (!_enterTeach)
            {
                _out.Add(PrologueCommand.EnemyHeld(enemy, false));
                return;
            }
            if (enemy == PrologueEnemy.Saber) Teach(enemy, HintAction.Parry, KEY_TEACH_SABER, "P2-01", "P2-02");
            else Teach(enemy, HintAction.Parry, KEY_TEACH_SPEAR, "P4-01", "P4-02"); // DEV-28: every weapon is met with Parry
        }

        /// <summary>The Disciple's own walk (<see cref="PrologueCommandKind.DiscipleMove"/>) reached its x.</summary>
        public void OnDiscipleArrived()
        {
            if (!_walkingToCentre) return;
            _walkingToCentre = false;
            _out.Add(PrologueCommand.LockControls(false));
            if (_entering.HasValue) StartEntrance(_entering.Value);
        }

        /// <summary>True while an enemy runs into arena A.</summary>
        public bool IsEntering => _entering.HasValue;

        /// <summary>An enemy's Tell 1 started sounding.</summary>
        public void OnTell1(PrologueEnemy enemy)
        {
            if (Beat != 6 || !_banditsIn || _dying) return;
            if (enemy == PrologueEnemy.BanditLeft) _out.Add(PrologueCommand.Call("P6-02"));
            else if (enemy == PrologueEnemy.BanditRight) _out.Add(PrologueCommand.Call("P6-04"));
        }

        /// <summary>An enemy's Stagger started (a Perfect).</summary>
        public void OnStaggered(PrologueEnemy enemy)
        {
            // DEV-28: a Perfect on the Spearman's last thrust staggers it: "He reels! Strike!", once.
            if (enemy == PrologueEnemy.Spearman && Beat == 4 && _engaged && !_dying) CallOnce("P4-04");
            if (enemy != PrologueEnemy.Saber || _dying) return;
            if (!(Beat == 2 && _engaged) && Beat != 3) return;
            Beat = 3; // at once, the combo need not end (spec E)
            _staggered = true;
            _counterInStagger = false;
            _out.Add(PrologueCommand.Call("P3-01"));
        }

        /// <summary>A Counter landed on <paramref name="enemy"/>.</summary>
        public void OnCounter(PrologueEnemy enemy)
        {
            if (enemy == PrologueEnemy.Saber && _staggered) _counterInStagger = true;
        }

        /// <summary>An enemy's Stagger ended.</summary>
        public void OnStaggerEnded(PrologueEnemy enemy)
        {
            if (enemy != PrologueEnemy.Saber || !_staggered) return;
            _staggered = false;
            if (Beat == 3 && !_counterInStagger && !_saberDead && !_dying) CallOnce("P3-02");
        }

        /// <summary>An enemy died.</summary>
        public void OnEnemyDied(PrologueEnemy enemy)
        {
            switch (enemy)
            {
                case PrologueEnemy.Saber when (Beat == 2 && _engaged) || Beat == 3:
                    Beat = 3; // a Saber killed through Openings alone also ends beat 3
                    _saberDead = true;
                    _staggered = false;
                    _out.Add(PrologueCommand.Sequence(KEY_SABER_DEAD, false, "P3-03"));
                    break;
                case PrologueEnemy.Spearman when Beat == 4 && _engaged:
                    Open(PrologueArena.A, 5);
                    break;
                case PrologueEnemy.DartThrower when Beat == 5 && _engaged:
                    Open(PrologueArena.C, 6);
                    break;
                case PrologueEnemy.BanditLeft when Beat == 6 && _banditsIn && !_leftDead:
                    _leftDead = true;
                    _out.Add(PrologueCommand.Sequence(KEY_GOT_PAST, false, "P6-03"));
                    _out.Add(PrologueCommand.ElderPushBack(Settings.elderPushBack));
                    _out.Add(PrologueCommand.EnemyHeld(PrologueEnemy.BanditRight, false));
                    if (_rightDead) BanditsDone();
                    break;
                case PrologueEnemy.BanditRight when Beat == 6 && _banditsIn && !_rightDead:
                    _rightDead = true;
                    if (_leftDead) BanditsDone();
                    break;
            }
        }

        /// <summary>An enemy attack took health.</summary>
        public void OnPlayerHit()
        {
            if (Beat == 2 && _engaged && !_dying) CallOnce("P2-04");
        }

        /// <summary>A press came too early for an attack (a Whiff that carries the attack).</summary>
        public void OnEarlyWhiff()
        {
            if (Beat == 2 && _engaged && !_dying) CallOnce("P2-05");
        }

        /// <summary>A Perfect Parry sent the darts back at the Dart Thrower.</summary>
        public void OnDartsReflected()
        {
            if (Beat == 5 && _engaged && !_dying) CallOnce("P5-04");
        }

        /// <summary>Health changed.</summary>
        public void OnHealthChanged(int current, int max)
        {
            if (Beat < 2 || Beat > 6 || _drankEver || _dying || current <= 0 || max <= 0) return;
            if (current > Settings.lowHealthFraction * max + 1e-4f || _said.Contains("P7-03")) return;
            _said.Add("P7-03");
            _out.Add(PrologueCommand.Sequence(KEY_DEEP_WOUNDS, false, "P7-03"));
        }

        /// <summary>Tea was drunk.</summary>
        public void OnDrank()
        {
            _drankEver = true;
            if (Beat != 7 || !_beamFell || _drankAfterBeam) return; // a drink before the beam does not count
            _drankAfterBeam = true;
            _out.Add(PrologueCommand.Sequence(KEY_BETTER, true, "P7-04"));
        }

        /// <summary>The Disciple's health reached 0.</summary>
        public void OnPlayerDied()
        {
            _dying = true;
            _staggered = false;
        }

        /// <summary>The Disciple is back at <see cref="RespawnPoint"/> (full health, Tea 2, done by <c>PlayerHealth</c>).</summary>
        public void OnRespawned()
        {
            if (!_dying) return;
            _dying = false;
            if (!_engaged || (Beat == 6 && !_banditsIn)) return;
            PrologueRespawnPlan plan = PrologueRespawn.Plan(Beat, Layout, Settings);
            _feetX = plan.Point.x; // the Disciple is back there before its next OnFeet
            foreach (PrologueEnemyReset r in plan.Resets)
            {
                if (r.Enemy == PrologueEnemy.Saber && _saberDead) continue;
                if (RunsIn(r.Enemy))
                {
                    // Back at the right edge at full health, held, and running in again (no Tell 1 once, no TEACH).
                    _out.Add(PrologueCommand.EnemyReset(r.Enemy, true));
                    Enter(r.Enemy, false);
                    continue;
                }
                _out.Add(PrologueCommand.EnemyReset(r.Enemy, r.Held));
            }
            if (Beat == 6)
            {
                _leftDead = false;
                _rightDead = false;
            }
            _out.Add(PrologueCommand.ElderPlace(plan.ElderX));
            _out.Add(plan.ElderHolds ? PrologueCommand.ElderHold(plan.ElderX) : PrologueCommand.ElderFollow());
            _out.Add(PrologueCommand.Call(PrologueRespawnPlan.CALL));
        }

        /// <summary>Advances the timers (call every frame).</summary>
        public void Tick()
        {
            if (!_started) return;
            double now = Now;
            if (Due(ref _teachAt, now))
            {
                _teachPlaying = _teachKey;
                _out.Add(PrologueCommand.Sequence(_teachKey, false, _teachLines));
            }
            if (Due(ref _releaseAt, now)) SetComboHold(false);
            TickHall(now);
            if (Due(ref _slashAt, now))
            {
                _out.Add(PrologueCommand.Slash());
                _out.Add(PrologueCommand.Play(PrologueSound.Slash));
                _out.Add(PrologueCommand.ElderFall());
                _out.Add(PrologueCommand.Play(PrologueSound.ElderFall));
                _liveAt = now + Settings.elderFallToLineSeconds;
            }
            if (Due(ref _liveAt, now)) _out.Add(PrologueCommand.Sequence(KEY_LIVE, false, "P8-03"));
            if (Due(ref _blackAt, now)) _out.Add(PrologueCommand.Sequence(KEY_BLACK, false, "P8-04", "P8-05"));
        }

        /// <summary>Beat 7 from the crack (t0) on; every mark is t0 + a config time, on the game clock.</summary>
        private void TickHall(double now)
        {
            if (!double.IsNaN(_crackAt) && now >= _crackAt - 1e-9)
            {
                double t0 = _crackAt;
                _crackAt = double.NaN;
                _cracked = true;
                _out.Add(PrologueCommand.Play(PrologueSound.BeamCrack)); // the director plays it above the Elder
                _out.Add(PrologueCommand.StopSequence(KEY_ROOF_LEAD));    // cut at the dash
                _dustAt = t0 + Settings.dustAfterCrackSeconds;
                _pushAt = t0 + Settings.pushStartSeconds;
                _pushHitAt = t0 + Settings.pushEndSeconds;
                _beamDropAt = t0 + Settings.beamHitSeconds - Settings.beamFallSeconds;
                _beamAt = t0 + Settings.beamHitSeconds;
            }
            if (Due(ref _dustAt, now)) _out.Add(PrologueCommand.Dust());
            if (Due(ref _pushAt, now))
            {
                float seconds = Mathf.Max(0.01f, Settings.pushEndSeconds - Settings.pushStartSeconds);
                float speed = Mathf.Abs(Layout.elderLeadX - Layout.discipleStopX) / seconds;
                _out.Add(PrologueCommand.DiscipleMove(Layout.elderLeadX, speed, true));
            }
            if (Due(ref _pushHitAt, now)) _out.Add(PrologueCommand.ElderPushBack(Settings.elderPushDistance, 1));
            if (Due(ref _beamDropAt, now)) _out.Add(PrologueCommand.ShowBeam(Settings.beamFallSeconds));
            double hitAt = _beamAt;
            if (Due(ref _beamAt, now))
            {
                _beamFell = true;
                _out.Add(PrologueCommand.SetHealth(Settings.beamHealth));
                _out.Add(PrologueCommand.RefillTea(Settings.teaCharges)); // never stuck without Tea after the beam
                _out.Add(PrologueCommand.Play(PrologueSound.BeamFall));
                _out.Add(PrologueCommand.Play(PrologueSound.HitTaken));
                _out.Add(PrologueCommand.ShakeCamera(ShakeKind.Hit));
                _out.Add(PrologueCommand.Kneel(Settings.kneelSeconds));
                _out.Add(PrologueCommand.Sequence(KEY_ROOF, true, "P7-05", "P7-02"));
                _standAt = hitAt + Settings.kneelSeconds;
            }
            if (Due(ref _standAt, now)) _out.Add(PrologueCommand.LockControls(false));
        }

        private static bool Due(ref double at, double now)
        {
            if (double.IsNaN(at) || now < at - 1e-9) return false;
            at = double.NaN;
            return true;
        }

        // ---------- debug ----------

        /// <summary>
        /// Starts beat <paramref name="beat"/> (1…8) with the earlier beats done: their enemies gone, walls open, their TEACH
        /// counted as said. The Disciple and the Elder are put at the beat's respawn points; health and Tea full. Lines
        /// said once stay as they were.
        /// </summary>
        public void JumpTo(int beat)
        {
            beat = Mathf.Clamp(beat, 1, 8);
            ClearBeatState();
            _dying = false;
            IsFinished = false;
            _out.Add(PrologueCommand.ResetForJump());
            _out.Add(PrologueCommand.RefillAll());
            foreach (PrologueEnemy e in PrologueEnums.AllEnemies)
            {
                if (PrologueEnums.LastBeatOf(e) < beat)
                {
                    _out.Add(PrologueCommand.EnemyShow(e, false));
                    continue;
                }
                _out.Add(PrologueCommand.EnemyReset(e, true));
                if (PrologueEnums.AppearsLater(e)) _out.Add(PrologueCommand.EnemyShow(e, false));
            }
            Vector2 point = Layout.RespawnPoint(beat);
            _feetX = point.x;
            _out.Add(PrologueCommand.MovePlayer(point.x));
            _out.Add(PrologueCommand.ElderPlace(Layout.ElderRespawnX(beat)));
            _out.Add(PrologueCommand.ElderFollow());
            if (beat == 1)
            {
                Start();
                return;
            }
            _started = true;
            Beat = beat;
            if (beat == 3)
            {
                Lock(PrologueArena.A);
                _out.Add(PrologueCommand.ElderHold(Layout.ElderWaitX(PrologueArena.A)));
                _out.Add(PrologueCommand.ArmHits(HintAction.Parry));
                Enter(PrologueEnemy.Saber, false);
                return;
            }
            if (beat == 4)
            {
                Lock(PrologueArena.A);
                _out.Add(PrologueCommand.ElderHold(Layout.ElderWaitX(PrologueArena.A)));
                SpearmanIn();
                return;
            }
            OnFeet(point, true);
        }

        // ---------- steps ----------

        private void CallOnce(string id)
        {
            if (!_said.Add(id)) return;
            _out.Add(PrologueCommand.Call(id));
        }

        private void Lock(PrologueArena arena)
        {
            _engaged = true;
            LockedArena = arena;
            _out.Add(PrologueCommand.Walls(arena, true));
            _out.Add(PrologueCommand.CameraHold(arena));
        }

        private void EngageTeachArena(PrologueArena arena, PrologueEnemy enemy, HintAction hint, string teachKey,
            params string[] teach)
        {
            Lock(arena);
            _out.Add(PrologueCommand.ElderHold(Layout.ElderWaitX(arena)));
            if (PrologueEnums.AppearsLater(enemy)) _out.Add(PrologueCommand.EnemyShow(enemy, true));
            Teach(enemy, hint, teachKey, teach);
        }

        /// <summary>Beat 4 in arena A, walls still on: the Spearman comes in, its Tell 1 once, TEACH P4.</summary>
        private void SpearmanIn()
        {
            _saberDead = false;
            _staggered = false;
            _counterInStagger = false;
            Beat = 4;
            Enter(PrologueEnemy.Spearman, true);
        }

        private static bool RunsIn(PrologueEnemy e) => e == PrologueEnemy.Saber || e == PrologueEnemy.Spearman;

        /// <summary>
        /// <paramref name="enemy"/> comes into arena A from the right (held while running). When the Disciple stands too
        /// close to the right wall for it (Q-F2), the Disciple first walks to the arena's centre with the controls locked.
        /// </summary>
        private void Enter(PrologueEnemy enemy, bool teach)
        {
            _entering = enemy;
            _enterTeach = teach;
            float roomX = enemy == PrologueEnemy.Spearman ? Layout.spearmanRoomX : Layout.saberRoomX;
            if (_feetX > roomX)
            {
                _walkingToCentre = true;
                _out.Add(PrologueCommand.LockControls(true));
                _out.Add(PrologueCommand.DiscipleMove(Layout.arenaACentreX, Settings.discipleWalkSpeed, true));
                return;
            }
            StartEntrance(enemy);
        }

        private void StartEntrance(PrologueEnemy enemy)
        {
            float from = enemy == PrologueEnemy.Spearman ? Layout.spearmanEntryX : Layout.saberEntryX;
            _out.Add(PrologueCommand.EnemyShow(enemy, true));
            _out.Add(PrologueCommand.EnemyHeld(enemy, true));
            _out.Add(PrologueCommand.EnemyEnter(enemy, from));
        }

        private void Teach(PrologueEnemy enemy, HintAction hint, string teachKey, params string[] teach)
        {
            _out.Add(PrologueCommand.ArmHits(hint));
            SetComboHold(true);
            _out.Add(PrologueCommand.EnemyHeld(enemy, false));
            _out.Add(PrologueCommand.PreviewTell1(enemy, Settings.previewAheadSeconds));
            _teachKey = teachKey;
            _teachLines = teach;
            _teachAt = Now + Settings.previewAheadSeconds + Settings.previewToTeachSeconds;
        }

        private void BanditsIn()
        {
            _banditsIn = true;
            _out.Add(PrologueCommand.Callouts(false));
            SetComboHold(true);
            _out.Add(PrologueCommand.EnemyHeld(PrologueEnemy.BanditLeft, false));
            _out.Add(PrologueCommand.EnemyShow(PrologueEnemy.BanditLeft, true));
            _out.Add(PrologueCommand.EnemyHeld(PrologueEnemy.BanditRight, true));
            _out.Add(PrologueCommand.EnemyShow(PrologueEnemy.BanditRight, true));
            _out.Add(PrologueCommand.ElderHold(Layout.elderBlockX));
            _teachKey = KEY_TWO_BANDITS;
            _teachPlaying = KEY_TWO_BANDITS;
            _out.Add(PrologueCommand.Sequence(KEY_TWO_BANDITS, false, "P6-01"));
        }

        private void BanditsDone()
        {
            _out.Add(PrologueCommand.Callouts(true));
            Open(PrologueArena.D, 7);
        }

        private void GateIn()
        {
            _gateStarted = true;
            _engaged = true;
            _out.Add(PrologueCommand.LockControls(true));
            _out.Add(PrologueCommand.Play(PrologueSound.Flute));
            _out.Add(PrologueCommand.SectLeader());
            _out.Add(PrologueCommand.ElderHold(Layout.elderGateX));
            _out.Add(PrologueCommand.Sequence(KEY_FLUTE, false, "P8-01", "P8-02"));
        }

        private void Open(PrologueArena arena, int nextBeat)
        {
            _out.Add(PrologueCommand.Walls(arena, false));
            _out.Add(PrologueCommand.CameraRelease());
            _out.Add(PrologueCommand.ElderFollow());
            if (HoldsCombos) SetComboHold(false);
            ClearBeatState();
            Beat = nextBeat;
        }

        private void SetComboHold(bool on)
        {
            HoldsCombos = on;
            _out.Add(PrologueCommand.ComboHold(on));
        }

        private void ClearBeatState()
        {
            _engaged = false;
            LockedArena = null;
            HoldsCombos = false;
            _teachKey = null;
            _teachLines = null;
            _teachAt = double.NaN;
            _teachPlaying = null;
            _releaseAt = double.NaN;
            _saberDead = false;
            _staggered = false;
            _counterInStagger = false;
            _banditsIn = false;
            _leftDead = false;
            _rightDead = false;
            _leadTypedAt = double.NaN;
            _elderLeadAt = double.NaN;
            _crackAt = double.NaN;
            _cracked = false;
            _dustAt = _pushAt = _pushHitAt = double.NaN;
            _beamDropAt = _beamAt = _standAt = double.NaN;
            _beamFell = false;
            _drankAfterBeam = false;
            _entering = null;
            _enterTeach = false;
            _walkingToCentre = false;
            _gateStarted = false;
            _slashAt = double.NaN;
            _liveAt = double.NaN;
            _blackAt = double.NaN;
        }
    }
}
