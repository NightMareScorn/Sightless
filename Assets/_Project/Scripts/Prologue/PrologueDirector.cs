using System;
using System.Collections.Generic;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// The Prologue scene's glue (LD-01): feeds what happens in the scene to <see cref="PrologueBeatModel"/> and carries out
    /// the <see cref="PrologueCommand"/>s it answers with. It decides nothing itself.
    /// <list type="bullet">
    /// <item>In: the Disciple's feet, <see cref="CombatDirector"/> events (Tell 1, Stagger, Counter, death, hit, early press,
    /// reflected darts), <see cref="PlayerHealth"/> events (health, drink, death, respawn) and the
    /// end of the box sequences it started.</item>
    /// <item>Out: dialogue, walls, the camera hold, the Elder, the enemies (held, shown, reset, Tell 1 preview), the combo
    /// hold, the weapon CALLs, health / Tea, sounds, the beat 8 scene and the end screen.</item>
    /// <item>Respawn point: it is the <see cref="IRespawnOverride"/> of <see cref="PlayerHealth"/> (the beat's point).</item>
    /// <item>Dialogue queue (Q10): a Prologue sequence never replaces another one that is playing (it waits), except P7-04
    /// over P7-02; one replaced by something else (a hint showing a line again) counts as ended, so no beat waits forever.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(45)] // after PlayerHealth (40), before the CombatDirector (100)
    [DisallowMultipleComponent]
    public sealed class PrologueDirector : MonoBehaviour, IRespawnOverride
    {
        /// <summary>One arena's invisible walls.</summary>
        [Serializable]
        public struct ArenaWalls
        {
            /// <summary>The arena.</summary>
            public PrologueArena arena;
            /// <summary>Parent of its two wall colliders; active = locked.</summary>
            public GameObject walls;
        }

        /// <summary>The Prologue's own sounds (placeholders, LD-01 spec H).</summary>
        [Serializable]
        public struct Sounds
        {
            /// <summary>Alarm bell.</summary>
            public AudioClip bell;
            /// <summary>Wood cracking.</summary>
            public AudioClip beamCrack;
            /// <summary>Beam landing.</summary>
            public AudioClip beamFall;
            /// <summary>Hit taken (the ordinary one).</summary>
            public AudioClip hitTaken;
            /// <summary>Flute.</summary>
            public AudioClip flute;
            /// <summary>The cut.</summary>
            public AudioClip slash;
            /// <summary>The Elder falling.</summary>
            public AudioClip elderFall;
        }

        [SerializeField] private PrologueConfig config;
        [Tooltip("Positions of the beats (edit here to move a trigger, a respawn point, an Elder spot).")]
        [SerializeField] private PrologueLayout layout = PrologueLayout.Default;

        [Header("Systems")]
        [SerializeField] private CombatDirector combat;
        [SerializeField] private DialogueRunner runner;
        [SerializeField] private PlayerHealth health;
        [Tooltip("The Disciple (feet = its transform).")]
        [SerializeField] private Transform player;
        [OptionalReference]
        [SerializeField] private PlayerMotor motor;
        [OptionalReference]
        [SerializeField] private DialogueHints hints;
        [OptionalReference]
        [SerializeField] private CombatCallouts callouts;
        [OptionalReference]
        [SerializeField] private GameCamera gameCamera;
        [OptionalReference]
        [SerializeField] private ElderActor elder;
        [OptionalReference]
        [SerializeField] private PrologueEndScreen endScreen;

        [Header("Enemies")]
        [SerializeField] private RhythmEnemy saber;
        [SerializeField] private RhythmEnemy spearman;
        [SerializeField] private RhythmEnemy dartThrower;
        [SerializeField] private RhythmEnemy banditLeft;
        [SerializeField] private RhythmEnemy banditRight;

        [Header("Scene objects")]
        [SerializeField] private ArenaWalls[] arenaWalls = new ArenaWalls[0];
        [Tooltip("The Sect Leader (placeholder block), hidden until beat 8.")]
        [OptionalReference]
        [SerializeField] private GameObject sectLeader;
        [Tooltip("The fallen beam (prop_beam_burnt), hidden until it falls from the top of the frame by the Disciple (beat 7).")]
        [OptionalReference]
        [SerializeField] private GameObject beam;
        [Tooltip("Embers (vfx_embers_fall, played once) dropped from above the Elder before the beam (beat 7).")]
        [OptionalReference]
        [SerializeField] private Transform dust;
        [SerializeField, Min(0f)] private float dustStartHeight = 3.5f;
        [SerializeField, Min(0f)] private float dustFallDistance = 1.5f;
        [SerializeField, Min(0.01f)] private float dustFallSeconds = 0.6f;
        [Tooltip("A 3D source moved above the Elder for the crack: heard before it is seen (beat 7).")]
        [OptionalReference]
        [SerializeField] private AudioSource crackSource;
        [SerializeField, Min(0f)] private float crackHeight = 4f;
        [Tooltip("Kneeling when the body has no Disciple animation (tests): the body shrinks to this part of its height, feet kept on the floor.")]
        [SerializeField, Range(0.1f, 1f)] private float kneelHeight = 0.6f;
        [Tooltip("The cut (placeholder red block), flashed in beat 8.")]
        [OptionalReference]
        [SerializeField] private GameObject slashFlash;
        [SerializeField, Min(0.01f)] private float slashFlashSeconds = 0.15f;
        [Tooltip("The Disciple's body, laid down when it falls in beat 8.")]
        [OptionalReference]
        [SerializeField] private Transform discipleBody;

        [Header("Sounds")]
        [OptionalReference]
        [SerializeField] private AudioSource sfx;
        [SerializeField] private Sounds sounds;

        private PrologueBeatModel _model;
        private readonly List<PrologueCommand> _commands = new List<PrologueCommand>();
        private readonly List<PrologueCommand> _queue = new List<PrologueCommand>();
        private readonly Dictionary<PrologueEnemy, Vector3> _spawns = new Dictionary<PrologueEnemy, Vector3>();
        private string _playing;
        private bool _startingOwn;
        private bool _executing;
        private bool _comboHeld;
        private bool _locked;
        private bool _saberWasStaggered;
        private float _slashUntil = float.NegativeInfinity;
        private Func<bool> _comboHold;
        private Func<bool> _controlLock;
        private PrologueEntrance _entrance;        // an enemy running into arena A
        private bool _moving;                      // the Disciple walks by itself (motor frozen)
        private float _moveToX, _moveSpeed;
        private bool _moveFaceRight;
        private double _lastStepAt = double.NaN;
        private bool _elderLeading;
        private double _dustFrom = double.NaN;
        private Vector3 _dustStart;
        private double _beamFrom = double.NaN;
        private float _beamSeconds, _beamTopY, _beamX;
        private double _kneelUntil = double.NaN;
        private bool _kneelAnimated;
        private Vector3 _bodyScale, _bodyPos;

        /// <summary>The beat machine (valid after Awake).</summary>
        public PrologueBeatModel Model => _model;
        /// <summary>The layout in use.</summary>
        public PrologueLayout Layout => layout;
        /// <summary>The Prologue sequence playing now (its key), or null.</summary>
        public string PlayingKey => _playing;
        /// <summary>Sequences waiting for the box.</summary>
        public int QueuedSequences => _queue.Count;

        private PrologueSettings Settings => config != null ? config.Settings : PrologueSettings.Default;
        private double Now => combat != null && combat.Clock != null ? combat.Clock.Now : Time.timeAsDouble;

        private void Awake()
        {
            if (combat == null || runner == null || health == null || player == null)
                Debug.LogError("[Prologue] combat, runner, health and player must be assigned.", this);
            var clock = new FuncClock(() => Now);
            _model = new PrologueBeatModel(clock, Settings, layout);
            foreach (PrologueEnemy e in PrologueEnums.AllEnemies)
            {
                RhythmEnemy enemy = EnemyOf(e);
                if (enemy != null) _spawns[e] = enemy.transform.position;
            }
            _comboHold = () => _comboHeld;
            _controlLock = () => _locked;
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.SetRespawnOverride(this);
                health.AddControlLock(_controlLock);
                health.HealthChanged += OnHealthChanged;
                health.Drank += OnDrank;
                health.Died += OnPlayerDied;
                health.Respawned += OnRespawned;
            }
            if (combat != null)
            {
                combat.AddComboHold(_comboHold);
                combat.Tell1Started += OnTell1;
                combat.EnemyStaggered += OnStaggered;
                combat.StrikeLanded += OnStrikeLanded;
                combat.EnemyDied += OnEnemyDied;
                combat.PlayerHit += OnPlayerHit;
                combat.Judged += OnJudged;
            }
            if (runner != null)
            {
                runner.SequenceStarted += OnSequenceStarted;
                runner.SequenceFinished += OnSequenceFinished;
                runner.LineTyped += OnLineTyped;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.SetRespawnOverride(null);
                health.RemoveControlLock(_controlLock);
                health.HealthChanged -= OnHealthChanged;
                health.Drank -= OnDrank;
                health.Died -= OnPlayerDied;
                health.Respawned -= OnRespawned;
            }
            if (combat != null)
            {
                combat.RemoveComboHold(_comboHold);
                combat.Tell1Started -= OnTell1;
                combat.EnemyStaggered -= OnStaggered;
                combat.StrikeLanded -= OnStrikeLanded;
                combat.EnemyDied -= OnEnemyDied;
                combat.PlayerHit -= OnPlayerHit;
                combat.Judged -= OnJudged;
            }
            if (runner != null)
            {
                runner.SequenceStarted -= OnSequenceStarted;
                runner.SequenceFinished -= OnSequenceFinished;
                runner.LineTyped -= OnLineTyped;
            }
        }

        private void Start()
        {
            _model.Start();
            Execute();
        }

        private void Update() => Step();

        /// <summary>One frame (Update; tests call it directly).</summary>
        public void Step()
        {
            _model.Settings = Settings;
            if (player != null) _model.OnFeet(player.position, motor == null || !motor.isActiveAndEnabled || motor.IsGrounded);
            CheckWallPush();
            if (saber != null)
            {
                bool staggered = saber.isActiveAndEnabled && saber.IsStaggered;
                if (_saberWasStaggered && !staggered) _model.OnStaggerEnded(PrologueEnemy.Saber);
                _saberWasStaggered = staggered;
            }
            double now = Now;
            float dt = double.IsNaN(_lastStepAt) ? 0f : Mathf.Max(0f, (float)(now - _lastStepAt));
            _lastStepAt = now;
            StepEntrance(dt);
            StepDiscipleMove(dt);
            StepHall(now);
            _model.Tick();
            Execute();
            if (slashFlash != null && slashFlash.activeSelf && Time.time >= _slashUntil) slashFlash.SetActive(false);
        }

        /// <summary>Starts beat <paramref name="beat"/> with the earlier ones done (debug keys).</summary>
        public void JumpTo(int beat)
        {
            _model.JumpTo(beat);
            Execute();
        }

        /// <inheritdoc />
        public bool TryGetRespawnPoint(out Vector2 feet)
        {
            feet = _model != null ? _model.RespawnPoint : (Vector2)player.position;
            return _model != null;
        }

        // ---------- events in ----------

        private bool TryEnemy(object source, out PrologueEnemy e)
        {
            foreach (PrologueEnemy k in PrologueEnums.AllEnemies)
            {
                RhythmEnemy enemy = EnemyOf(k);
                if (enemy != null && ReferenceEquals(enemy, source))
                {
                    e = k;
                    return true;
                }
            }
            e = default;
            return false;
        }

        private void OnTell1(Tell1Info info)
        {
            if (TryEnemy(info.Source, out PrologueEnemy e)) Feed(() => _model.OnTell1(e));
        }

        private void OnStaggered(IStrikeTarget t)
        {
            if (TryEnemy(t, out PrologueEnemy e)) Feed(() => _model.OnStaggered(e));
        }

        private void OnStrikeLanded(IStrikeTarget t, StrikeOutcome o)
        {
            if (o.WasCounter && TryEnemy(t, out PrologueEnemy e)) Feed(() => _model.OnCounter(e));
        }

        private void OnEnemyDied(IStrikeTarget t)
        {
            if (TryEnemy(t, out PrologueEnemy e)) Feed(() => _model.OnEnemyDied(e));
        }

        private void OnPlayerHit(JudgementRecord r, int damage) => Feed(_model.OnPlayerHit);

        private void OnJudged(JudgementRecord r)
        {
            if (r.Result == CombatResult.Whiff && r.Attack != null) Feed(_model.OnEarlyWhiff);
            else if (r.Result == CombatResult.Perfect && dartThrower != null && ReferenceEquals(r.Source, dartThrower))
                Feed(_model.OnDartsReflected);
        }

        private void OnHealthChanged(int current, int max) => Feed(() => _model.OnHealthChanged(current, max));
        private void OnDrank(DrinkOutcome o) => Feed(_model.OnDrank);
        private void OnPlayerDied() => Feed(_model.OnPlayerDied);
        private void OnRespawned(RespawnPlan plan) => Feed(_model.OnRespawned);

        private void Feed(Action a)
        {
            if (_model == null) return;
            a();
            Execute();
        }

        // ---------- dialogue queue (Q10) ----------

        private void OnSequenceStarted(IReadOnlyList<DialogueLine> lines)
        {
            if (_startingOwn || _playing == null) return;
            string replaced = _playing; // something else took the box: count ours as ended
            _playing = null;
            _model.OnSequenceFinished(replaced);
            Execute();
        }

        private void OnLineTyped(DialogueLine line) => Feed(() => _model.OnLineTyped(line.Id));

        private void OnSequenceFinished()
        {
            if (_startingOwn) return;
            string ended = _playing;
            _playing = null;
            if (ended != null) _model.OnSequenceFinished(ended);
            PlayNextQueued();
            Execute();
        }

        private void PlaySequence(in PrologueCommand c)
        {
            if (_playing != null && !c.Interrupt)
            {
                _queue.Add(c);
                return;
            }
            string replaced = _playing;
            StartOwn(c);
            if (replaced != null) _model.OnSequenceFinished(replaced);
        }

        private void StartOwn(in PrologueCommand c)
        {
            _startingOwn = true;
            try
            {
                var ids = new List<string>(c.Lines);
                _playing = runner != null && runner.PlaySequence(ids) ? c.Key : null;
            }
            finally
            {
                _startingOwn = false;
            }
            if (_playing == null) _model.OnSequenceFinished(c.Key); // nothing to show: never wait for it
        }

        private void PlayNextQueued()
        {
            if (_playing != null || _queue.Count == 0) return;
            PrologueCommand next = _queue[0];
            _queue.RemoveAt(0);
            StartOwn(next);
        }

        // ---------- commands out ----------

        private void Execute()
        {
            if (_executing) return; // a command raised an event that fed the model: the loop below drains it
            _executing = true;
            try
            {
                for (int guard = 0; guard < 32; guard++)
                {
                    _commands.Clear();
                    if (_model.Drain(_commands) == 0) return;
                    foreach (PrologueCommand c in _commands) Run(c);
                }
            }
            finally
            {
                _executing = false;
            }
        }

        private void Run(in PrologueCommand c)
        {
            switch (c.Kind)
            {
                case PrologueCommandKind.PlaySequence: PlaySequence(c); break;
                case PrologueCommandKind.PlayCall: if (runner != null) runner.PlayCall(c.Key); break;
                case PrologueCommandKind.Sound: PlaySound(c.Sound); break;
                case PrologueCommandKind.Walls: SetWalls(c.Arena, c.Flag); break;
                case PrologueCommandKind.CameraHold:
                    if (gameCamera != null) gameCamera.SetHold(layout.CameraFocus(c.Arena), Settings.cameraBlendSeconds);
                    break;
                case PrologueCommandKind.CameraRelease:
                    if (gameCamera != null) gameCamera.SetHold(null, Settings.cameraBlendSeconds);
                    break;
                case PrologueCommandKind.ElderFollow: if (elder != null) elder.Follow(); break;
                case PrologueCommandKind.ElderHold:
                    if (elder != null) elder.Hold(c.Value, run: Mathf.Abs(elder.transform.position.x - c.Value) > 3f);
                    break;
                case PrologueCommandKind.ElderPlace: if (elder != null) elder.Place(c.Value); break;
                case PrologueCommandKind.ElderPushBack:
                    if (elder != null) elder.PushBack(c.Value, c.Value2 > 0f ? 1 : -1);
                    break;
                case PrologueCommandKind.ElderLead: StartElderLead(c.Value, c.Value2); break;
                case PrologueCommandKind.StopSequence: StopSequence(c.Key); break;
                case PrologueCommandKind.Dust: StartDust(); break;
                case PrologueCommandKind.Kneel: Kneel(c.Value); break;
                case PrologueCommandKind.ElderFall: if (elder != null) elder.Fall(); break;
                case PrologueCommandKind.ArmHits: if (hints != null) hints.ArmHits(c.Hint); break;
                case PrologueCommandKind.ComboHold: _comboHeld = c.Flag; break;
                case PrologueCommandKind.EnemyHeld: EnemyOf(c.Enemy)?.SetHeld(c.Flag); break;
                case PrologueCommandKind.EnemyShow:
                    RhythmEnemy shown = EnemyOf(c.Enemy);
                    if (shown != null && shown.gameObject.activeSelf != c.Flag) shown.gameObject.SetActive(c.Flag);
                    break;
                case PrologueCommandKind.EnemyReset: ResetEnemy(c.Enemy, c.Flag); break;
                case PrologueCommandKind.PreviewTell1: EnemyOf(c.Enemy)?.PlayTell1Preview(Now + c.Value); break;
                case PrologueCommandKind.Callouts: if (callouts != null) callouts.enabled = c.Flag; break;
                case PrologueCommandKind.SetHealth: if (health != null) health.SetHealthScripted(Mathf.RoundToInt(c.Value)); break;
                case PrologueCommandKind.RefillTea: if (health != null) health.SetTeaCharges(Mathf.RoundToInt(c.Value)); break;
                case PrologueCommandKind.RefillAll: if (health != null) health.RefillAll(); break;
                case PrologueCommandKind.Shake: if (gameCamera != null) gameCamera.Shake(c.Shake); break;
                case PrologueCommandKind.ShowBeam: DropBeam(c.Value); break;
                case PrologueCommandKind.LockControls: _locked = c.Flag; break;
                case PrologueCommandKind.SectLeader: if (sectLeader != null) sectLeader.SetActive(true); break;
                case PrologueCommandKind.Slash:
                    if (slashFlash != null)
                    {
                        slashFlash.SetActive(true);
                        _slashUntil = Time.time + slashFlashSeconds;
                    }
                    break;
                case PrologueCommandKind.DiscipleFall:
                    DiscipleFall();
                    break;
                case PrologueCommandKind.FadeToBlack: if (endScreen != null) endScreen.FadeToBlack(c.Value); break;
                case PrologueCommandKind.MovePlayer: MovePlayer(c.Value); break;
                case PrologueCommandKind.EnemyEnter: StartEntrance(c.Enemy, c.Value); break;
                case PrologueCommandKind.DiscipleMove: StartDiscipleMove(c.Value, c.Value2, c.Flag); break;
                case PrologueCommandKind.ResetForJump: ResetForJump(); break;
                case PrologueCommandKind.End:
                    Debug.Log("[Prologue] complete.", this);
                    if (endScreen != null) endScreen.ShowEnd();
                    break;
            }
        }

        private RhythmEnemy EnemyOf(PrologueEnemy e)
        {
            switch (e)
            {
                case PrologueEnemy.Saber: return saber;
                case PrologueEnemy.Spearman: return spearman;
                case PrologueEnemy.DartThrower: return dartThrower;
                case PrologueEnemy.BanditLeft: return banditLeft;
                default: return banditRight;
            }
        }

        private void ResetEnemy(PrologueEnemy e, bool held)
        {
            RhythmEnemy enemy = EnemyOf(e);
            if (enemy == null) return;
            if (_entrance != null && _entrance.Enemy == e) _entrance = null;
            enemy.SetHeld(held);
            enemy.ResetToStart(_spawns.TryGetValue(e, out Vector3 p) ? p : enemy.transform.position);
        }

        private void SetWalls(PrologueArena arena, bool on)
        {
            foreach (ArenaWalls w in arenaWalls)
                if (w.arena == arena && w.walls != null && w.walls.activeSelf != on) w.walls.SetActive(on);
        }

        /// <summary>True when the walls of <paramref name="arena"/> are on (tests, readout).</summary>
        public bool WallsOn(PrologueArena arena)
        {
            foreach (ArenaWalls w in arenaWalls)
                if (w.arena == arena && w.walls != null) return w.walls.activeSelf;
            return false;
        }

        /// <summary>True while the beat holds new combos.</summary>
        public bool HoldsCombos => _comboHeld;
        /// <summary>True while beat 8 locks the controls.</summary>
        public bool LocksControls => _locked;

        private void PlaySound(PrologueSound s)
        {
            AudioClip clip = s switch
            {
                PrologueSound.Bell => sounds.bell,
                PrologueSound.BeamCrack => sounds.beamCrack,
                PrologueSound.BeamFall => sounds.beamFall,
                PrologueSound.HitTaken => sounds.hitTaken,
                PrologueSound.Flute => sounds.flute,
                PrologueSound.Slash => sounds.slash,
                _ => sounds.elderFall,
            };
            if (s == PrologueSound.BeamCrack && crackSource != null && clip != null)
            {
                // Above the Elder: the crack is placed before it is seen (fix 1 D).
                float x = elder != null ? elder.transform.position.x : layout.elderLeadX;
                crackSource.transform.position = new Vector3(x, layout.groundFeetY + crackHeight, 0f);
                crackSource.PlayOneShot(clip);
                return;
            }
            if (sfx != null && clip != null) sfx.PlayOneShot(clip);
        }

        // ---------- beat 7 (fix 1 D) ----------

        /// <summary>True while the Elder walks ahead into the hall.</summary>
        public bool ElderLeading => _elderLeading;
        /// <summary>True while the Disciple kneels after the beam.</summary>
        public bool Kneeling => !double.IsNaN(_kneelUntil);

        private void StartElderLead(float x, float speed)
        {
            if (elder == null)
            {
                _model.OnElderLeadArrived();
                return;
            }
            _elderLeading = true;
            elder.Lead(x, speed);
        }

        private void StopSequence(string key)
        {
            _queue.RemoveAll(q => q.Key == key);
            if (_playing == key && runner != null) runner.Sequence.Stop(); // reported through SequenceFinished
        }

        private void StartDust()
        {
            if (dust == null) return;
            float x = elder != null ? elder.transform.position.x : layout.elderLeadX;
            _dustStart = new Vector3(x, layout.groundFeetY + dustStartHeight, 0f);
            dust.position = _dustStart;
            dust.gameObject.SetActive(true);
            _dustFrom = Now;
        }

        private void DropBeam(float seconds)
        {
            if (beam == null) return;
            _beamX = layout.elderLeadX;
            Camera cam = Camera.main;
            _beamTopY = cam != null && cam.orthographic ? cam.transform.position.y + cam.orthographicSize
                : layout.groundFeetY + 10f;
            _beamSeconds = Mathf.Max(0.01f, seconds);
            beam.transform.position = new Vector3(_beamX, _beamTopY, beam.transform.position.z);
            beam.SetActive(true);
            _beamFrom = Now;
        }

        /// <summary>The Disciple's animation driver (ART-14), found from the body sprite; null in a scene without one.</summary>
        private PlayerAnimationDriver DiscipleAnimation => discipleBody != null ? discipleBody.GetComponentInParent<PlayerAnimationDriver>() : null;

        /// <summary>Beat 8: the death clip plays and its last frame holds (the old placeholder laid the body down).</summary>
        private void DiscipleFall()
        {
            if (discipleBody == null) return;
            PlayerAnimationDriver anim = DiscipleAnimation;
            if (anim != null)
            {
                _kneelAnimated = false; // a kneel still running must not clear the fall
                anim.PlayScripted(DiscipleAction.Death);
            }
            else discipleBody.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private void Kneel(float seconds)
        {
            PlayerAnimationDriver anim = DiscipleAnimation;
            if (double.IsNaN(_kneelUntil) && anim != null)
            {
                // ART-14: frame 1 of Death (one knee down, leaning on the sword), held for the kneel.
                anim.PlayScripted(DiscipleAction.Death, startFrame: 1, hold: true);
                _kneelAnimated = true;
            }
            else if (double.IsNaN(_kneelUntil) && discipleBody != null)
            {
                _bodyScale = discipleBody.localScale;
                _bodyPos = discipleBody.localPosition;
                var sr = discipleBody.GetComponent<SpriteRenderer>();
                float bottom = sr != null ? sr.bounds.min.y : discipleBody.position.y;
                discipleBody.localScale = new Vector3(_bodyScale.x, _bodyScale.y * kneelHeight, _bodyScale.z);
                if (sr != null) discipleBody.position += Vector3.up * (bottom - sr.bounds.min.y); // feet stay down
            }
            _kneelUntil = Now + seconds;
        }

        private void StandFromKneel()
        {
            if (double.IsNaN(_kneelUntil)) return;
            _kneelUntil = double.NaN;
            if (_kneelAnimated)
            {
                _kneelAnimated = false;
                DiscipleAnimation?.ClearScripted();
                return;
            }
            if (discipleBody == null) return;
            discipleBody.localScale = _bodyScale;
            discipleBody.localPosition = _bodyPos;
        }

        private void StepHall(double now)
        {
            if (_elderLeading && elder != null && elder.Model.ReachedHold)
            {
                _elderLeading = false;
                elder.Face(player != null && player.position.x < elder.transform.position.x ? -1 : 1);
                _model.OnElderLeadArrived();
            }
            if (!double.IsNaN(_dustFrom) && dust != null)
            {
                float k = Mathf.Clamp01((float)((now - _dustFrom) / dustFallSeconds));
                dust.position = _dustStart + Vector3.down * (dustFallDistance * k);
                if (k >= 1f)
                {
                    _dustFrom = double.NaN;
                    dust.gameObject.SetActive(false);
                }
            }
            if (!double.IsNaN(_beamFrom) && beam != null)
            {
                float k = Mathf.Clamp01((float)((now - _beamFrom) / _beamSeconds));
                float y = Mathf.Lerp(_beamTopY, layout.groundFeetY, k * k); // falls, faster at the end
                beam.transform.position = new Vector3(_beamX, y, beam.transform.position.z);
                if (k >= 1f) _beamFrom = double.NaN;
            }
            if (!double.IsNaN(_kneelUntil) && now >= _kneelUntil - 1e-9) StandFromKneel();
        }

        private void ClearHall()
        {
            _elderLeading = false;
            _dustFrom = double.NaN;
            _beamFrom = double.NaN;
            if (dust != null) dust.gameObject.SetActive(false);
            StandFromKneel();
        }

        /// <summary>The enemy that is running into arena A, or null (tests, readout).</summary>
        public PrologueEnemy? EnteringEnemy => _entrance?.Enemy;
        /// <summary>True while the Disciple walks by itself.</summary>
        public bool DiscipleWalking => _moving;

        /// <summary>
        /// <paramref name="e"/> appears at <paramref name="fromX"/> and runs in (it is held: out of the fight). It stops at its
        /// attack reach − <see cref="PrologueSettings.entryStopMargin"/> from the Disciple; the Spearman never right of
        /// <see cref="PrologueLayout.spearmanMaxStopX"/>.
        /// </summary>
        /// <summary>Touching a wall means the body's side is within this of it, u (fix 1 B).</summary>
        public const float WALL_TOUCH = 0.1f;
        /// <summary>Holding toward the wall means |move| at least this.</summary>
        public const float WALL_PUSH_INPUT = 0.5f;
        private const float DEFAULT_HALF_WIDTH = 0.3f;

        /// <summary>
        /// Reports to the model when the Disciple pushes into a wall of the locked arena: its side within
        /// <see cref="WALL_TOUCH"/> of the wall and the move input toward it at least <see cref="WALL_PUSH_INPUT"/>,
        /// grounded or not. Arena D counts both walls like the others.
        /// </summary>
        private void CheckWallPush()
        {
            if (player == null || motor == null || _moving || !_model.LockedArena.HasValue) return;
            PrologueArena arena = _model.LockedArena.Value;
            if (arena == PrologueArena.Hall) return;
            if (!PushesWall(player.position.x, PlayerHalfWidth(), motor.MoveInput, layout.Edges(arena))) return;
            bool boxOpen = runner != null && runner.Sequence.IsActive;
            _model.OnPushingWall(arena, boxOpen);
        }

        /// <summary>
        /// True when a body centred at <paramref name="x"/> (half width <paramref name="halfWidth"/>) touches a wall at
        /// <paramref name="edges"/> (left, right) within <see cref="WALL_TOUCH"/> and <paramref name="move"/> holds toward it
        /// at least <see cref="WALL_PUSH_INPUT"/>.
        /// </summary>
        public static bool PushesWall(float x, float halfWidth, float move, Vector2 edges)
        {
            if (Mathf.Abs(move) < WALL_PUSH_INPUT) return false;
            if (move < 0f) return x - halfWidth - edges.x <= WALL_TOUCH;
            return edges.y - (x + halfWidth) <= WALL_TOUCH;
        }

        private float PlayerHalfWidth()
        {
            var box = player.GetComponent<BoxCollider2D>();
            return box != null ? box.size.x * 0.5f * Mathf.Abs(player.lossyScale.x) : DEFAULT_HALF_WIDTH;
        }

        private void StartEntrance(PrologueEnemy e, float fromX)
        {
            RhythmEnemy enemy = EnemyOf(e);
            if (enemy == null)
            {
                _model.OnEntranceArrived(e);
                return;
            }
            float reach = enemy.Attack != null ? enemy.Attack.ReachUnits : 2f;
            float maxStop = e == PrologueEnemy.Spearman ? Mathf.Min(fromX, layout.spearmanMaxStopX) : fromX;
            _entrance = new PrologueEntrance(e, fromX, reach - Settings.entryStopMargin, Settings.entrySpeed, maxStop);
            enemy.transform.position = new Vector3(fromX, layout.groundFeetY, enemy.transform.position.z);
        }

        private void StepEntrance(float dt)
        {
            if (_entrance == null) return;
            RhythmEnemy enemy = EnemyOf(_entrance.Enemy);
            if (enemy == null || player == null)
            {
                _entrance = null;
                return;
            }
            bool arrived = _entrance.Step(player.position.x, dt);
            Vector3 p = enemy.transform.position;
            enemy.transform.position = new Vector3(_entrance.X, p.y, p.z);
            if (!arrived) return;
            PrologueEnemy who = _entrance.Enemy;
            _entrance = null;
            _model.OnEntranceArrived(who);
        }

        /// <summary>The Disciple walks to <paramref name="x"/> by itself: motor frozen, the feet moved along the ground.</summary>
        private void StartDiscipleMove(float x, float speed, bool faceRight)
        {
            _moving = true;
            _moveToX = x;
            _moveSpeed = Mathf.Max(0.1f, speed);
            _moveFaceRight = faceRight;
            if (motor != null && motor.isActiveAndEnabled)
            {
                motor.Freeze();
                if (player != null) motor.Face(x >= player.position.x ? 1 : -1);
            }
        }

        private void StepDiscipleMove(float dt)
        {
            if (!_moving || player == null) return;
            float x = Mathf.MoveTowards(player.position.x, _moveToX, _moveSpeed * dt);
            var feet = new Vector2(x, layout.groundFeetY);
            // Standing, at the walk's own speed: the game clock steps (dt is 0 on some frames), the walk does not stop.
            if (motor != null && motor.isActiveAndEnabled && motor.Config != null) motor.WalkFrozen(feet, _moveSpeed);
            else player.position = feet;
            if (Mathf.Abs(x - _moveToX) > 1e-4f) return;
            StopDiscipleMove();
            if (motor != null) motor.Face(_moveFaceRight ? 1 : -1);
            _model.OnDiscipleArrived();
        }

        private void StopDiscipleMove()
        {
            if (!_moving) return;
            _moving = false;
            if (motor != null && motor.isActiveAndEnabled) motor.Unfreeze();
        }

        private void MovePlayer(float x)
        {
            var feet = new Vector2(x, layout.groundFeetY);
            if (motor != null && motor.isActiveAndEnabled && motor.Config != null) motor.Teleport(feet);
            else if (player != null) player.position = feet;
            if (gameCamera != null) gameCamera.CutToPlayer();
        }

        private void ResetForJump()
        {
            _entrance = null;
            StopDiscipleMove();
            ClearHall();
            _queue.Clear();
            _playing = null;
            _startingOwn = true;
            try
            {
                if (runner != null) runner.StopAll();
            }
            finally
            {
                _startingOwn = false;
            }
            foreach (PrologueArena a in PrologueEnums.AllArenas) SetWalls(a, false);
            if (gameCamera != null)
            {
                gameCamera.SetHold(null, Settings.cameraBlendSeconds);
                gameCamera.CutToPlayer();
            }
            _comboHeld = false;
            _locked = false;
            if (callouts != null) callouts.enabled = true;
            if (sectLeader != null) sectLeader.SetActive(false);
            if (beam != null) beam.SetActive(false);
            if (slashFlash != null) slashFlash.SetActive(false);
            if (elder != null) elder.StandUp();
            if (discipleBody != null) discipleBody.localRotation = Quaternion.identity;
            _kneelAnimated = false;
            DiscipleAnimation?.ClearScripted();
            if (endScreen != null) endScreen.Clear();
            if (combat != null) combat.CancelEnemyAttacks();
        }

        private void OnDrawGizmos()
        {
            PrologueLayout l = layout;
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
            foreach (PrologueArena a in PrologueEnums.AllArenas)
            {
                float x = l.LockX(a);
                Gizmos.DrawLine(new Vector3(x, 1f), new Vector3(x, 4f));
            }
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.9f);
            if (l.respawnX != null)
                for (int i = 0; i < l.respawnX.Length; i++)
                    Gizmos.DrawWireSphere(new Vector3(l.respawnX[i], l.groundFeetY + 0.3f), 0.3f);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            foreach (float x in new[] { l.yardEndX, l.banditsX, l.elderLeadX, l.gateX })
                Gizmos.DrawLine(new Vector3(x, 1f), new Vector3(x, 6f));
        }

        /// <summary>A function as an <see cref="Sightless.Core.Timing.IGameClock"/>.</summary>
        private sealed class FuncClock : Sightless.Core.Timing.IGameClock
        {
            private readonly Func<double> _now;
            public FuncClock(Func<double> now) => _now = now;
            public double Now => _now();
        }
    }
}
