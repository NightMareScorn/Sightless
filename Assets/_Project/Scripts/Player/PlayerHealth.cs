using System;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Input;
using Sightless.World;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// The Disciple's health, Tea, death and hazard returns in the scene (DEV-08; GDD 2.6, 2.7, 2.9). Thin glue around
    /// <see cref="PlayerHealthModel"/> and <see cref="PlayerLifeModel"/> on the shared game clock:
    /// <list type="bullet">
    /// <item>Enemy hits come from <see cref="CombatDirector.PlayerHit"/> (already filtered for invulnerability).</item>
    /// <item>Tea (Q, <see cref="InputReader.TeaPressed"/>): denied while dying, returning to SafeGround, during a
    /// Strike / Counter, a roll / air-dash or a hard landing; otherwise <see cref="PlayerHealthModel.TryDrink"/>, and 0.4 s
    /// of locked controls.</item>
    /// <item>Pits and spikes from <see cref="PlayerHazardSensor"/>: −20, then 0.5 s frozen and hidden, then SafeGround
    /// (<see cref="RoomTracker.SafePointFor"/>) and 1.0 s invulnerable (or what was left, if longer). While invulnerable,
    /// spikes do nothing (config) and a pit takes no damage but still brings the player back.</item>
    /// <item>Death: 1.0 s frozen, every pending enemy attack cancelled, no new Tell 1 until respawn + 1.5 s; then the
    /// <see cref="RespawnRules"/> plan (Tea left: in place, −1 charge; none: the room's door and a room reset), full health,
    /// 3.0 s invulnerable, camera cut.</item>
    /// <item>With a dream loop (<see cref="IDreamLoop"/>, DEV-14) no Tea left means a dream wake instead: the screen darkens,
    /// on the black screen the area is reset and the Disciple moved to the Ash Shrine with full health and full Tea
    /// (<see cref="DreamReset"/>), the screen lightens, then the usual respawn invulnerability and enemy hold.</item>
    /// <item>A level may give the respawn point instead (<see cref="IRespawnOverride"/>, the Prologue, LD-01): a
    /// <see cref="RespawnKind.Checkpoint"/> there, full health, Tea refilled, no room reset.</item>
    /// <item>Camera shake (GDD 2.10, <see cref="CombatShakeRules"/>): an enemy hit that took health shakes Hit, a Counter
    /// that landed shakes Counter.</item>
    /// </list>
    /// The invulnerability it adds to the <see cref="CombatDirector"/> covers dying, returning and the i-frames after them.
    /// Placeholder look (no animation yet): grey while dead, hidden while returning, fast blink while appearing (1.5 s),
    /// slow blink for the rest of the invulnerability.
    /// </summary>
    [DefaultExecutionOrder(40)] // after input delivery, before PlayerStrike (50) and the CombatDirector (100)
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private PlayerHealthConfig config;
        [SerializeField] private CombatDirector combat;
        [SerializeField] private InputReader input;
        [SerializeField] private PlayerMotor motor;
        [Tooltip("Optional: the Strike, to deny Tea during a Strike / Counter and to drop it at death.")]
        [OptionalReference]
        [SerializeField] private PlayerStrike strike;
        [Tooltip("Optional: pits and spikes.")]
        [OptionalReference]
        [SerializeField] private PlayerHazardSensor sensor;
        [Tooltip("Optional: the player's room (door, SafeGround, enemies to reset).")]
        [OptionalReference]
        [SerializeField] private RoomTracker rooms;
        [Tooltip("Optional: cut to the player after a respawn or a move to SafeGround (GDD 2.10).")]
        [OptionalReference]
        [SerializeField] private GameCamera gameCamera;
        [Tooltip("Optional: a level that gives the respawn point (the Prologue). Must implement IRespawnOverride.")]
        [OptionalReference]
        [SerializeField] private MonoBehaviour respawnOverride;
        [Tooltip("Optional: the scene's dream loop (DEV-14): no Tea left wakes at the Ash Shrine. Must implement IDreamLoop. " +
                 "Empty: no Tea left goes back to the room's door (the sandboxes).")]
        [OptionalReference]
        [SerializeField] private MonoBehaviour dreamLoop;
        [Tooltip("Placeholder look. Empty: the first SpriteRenderer under the player.")]
        [OptionalReference]
        [SerializeField] private SpriteRenderer body;

        [Header("Placeholder look")]
        [SerializeField] private Color deadTint = new Color(0.25f, 0.25f, 0.3f, 1f);
        [SerializeField, Min(0.1f)] private float appearingBlinkHz = 8f;
        [SerializeField, Min(0.1f)] private float invulnerableBlinkHz = 4f;

        private PlayerHealthModel _health;
        private PlayerLifeModel _life;
        private Func<bool> _invulnerable;
        private IRespawnOverride _respawnOverride;
        private IDreamLoop _dreamLoop;
        private readonly System.Collections.Generic.List<Func<bool>> _controlLocks = new System.Collections.Generic.List<Func<bool>>();
        private Color _bodyColor = Color.white;
        private bool _bodyColorKnown;

        /// <summary>Health and Tea (valid after Awake).</summary>
        public PlayerHealthModel Model => _health;
        /// <summary>Death / respawn / hazard cycle (valid after Awake).</summary>
        public PlayerLifeModel Life => _life;
        /// <summary>The tuning in use.</summary>
        public PlayerHealthConfig Config => config;

        /// <summary>Health changed: (current, max). The HUD and the Prologue (beat 7: Tea key at ≤ 40%) listen here.</summary>
        public event Action<int, int> HealthChanged;
        /// <summary>Tea charges changed: (charges, max).</summary>
        public event Action<int, int> TeaChanged;
        /// <summary>Tea was drunk (<see cref="DrinkOutcome.Drank"/> or <see cref="DrinkOutcome.DrankLast"/>).</summary>
        public event Action<DrinkOutcome> Drank;
        /// <summary>A Tea press was ignored (no charge used): the reason.</summary>
        public event Action<DrinkOutcome> DrinkDenied;
        /// <summary>Health reached 0: the death time starts.</summary>
        public event Action Died;
        /// <summary>The death time ended and the player is back (the hook for the room-entry Echo, DEV-23).</summary>
        public event Action<RespawnPlan> Respawned;
        /// <summary>
        /// A dream wake reached the black screen (DEV-14): the area was reset and the Disciple moved to the Ash Shrine with
        /// full health and Tea. The wake sound plays here. <see cref="Respawned"/> follows when the screen is light again.
        /// </summary>
        public event Action<RespawnPlan> DreamReset;
        /// <summary>
        /// A pit or spikes took effect (DEV-14 Q5): raised at the touch, also when it kills, and for a pit while
        /// invulnerable (no damage, still back to SafeGround). Not raised for spikes ignored while invulnerable.
        /// </summary>
        public event Action<HazardKind> HazardHurt;
        /// <summary>The player was put back on SafeGround after a pit or spikes.</summary>
        public event Action<Vector2> ReturnedToSafeGround;

        /// <summary>Game-clock now (the combat clock; Unity time when there is none).</summary>
        public double Now => combat != null && combat.Clock != null ? combat.Clock.Now : Time.timeAsDouble;

        /// <summary>
        /// True while no control acts: drinking, dying, returning to SafeGround, or while any lock added with
        /// <see cref="AddControlLock"/> says so (a dialogue with <c>lock = yes</c>, DEV-06 spec C). The one place every
        /// control asks: the motor binder, the combat input, the Strike, Tea, and later Tap / Echo.
        /// </summary>
        public bool ControlsLocked => _life != null && _life.ControlsLocked(Now) || IsLockedExternally;

        /// <summary>True while a lock added with <see cref="AddControlLock"/> holds (not drinking / dying / returning).</summary>
        public bool IsLockedExternally
        {
            get
            {
                for (int i = 0; i < _controlLocks.Count; i++)
                    if (_controlLocks[i]()) return true;
                return false;
            }
        }

        /// <summary>
        /// Adds a source that locks every control while it returns true (DEV-06: a locking dialogue sequence). Same pattern
        /// as <see cref="CombatDirector.AddInvulnerability"/>; no second lock path.
        /// </summary>
        public void AddControlLock(Func<bool> source)
        {
            if (source != null && !_controlLocks.Contains(source)) _controlLocks.Add(source);
        }

        /// <summary>Removes a source added with <see cref="AddControlLock"/>.</summary>
        public void RemoveControlLock(Func<bool> source) => _controlLocks.Remove(source);
        /// <summary>
        /// True while playing: not dying and not being moved back to SafeGround (DEV-25 Q6: patrolling enemies stand still
        /// otherwise). True before the first frame too.
        /// </summary>
        public bool IsPlaying => _life == null || _life.IsAlive;
        /// <summary>True while dying, returning, or in the i-frames after a respawn / return (not the Counter's).</summary>
        public bool IsInvulnerable => _life != null && _life.IsInvulnerable(Now);
        /// <summary>True while health is at or under the low threshold (heartbeat, Danger bar) and the player is alive.</summary>
        public bool IsLowHealth => _health != null && _life.IsAlive && !_health.IsDead
                                   && _health.Fraction <= LowHealthFraction + 1e-6f;
        /// <summary>The low-health threshold, fraction of max.</summary>
        public float LowHealthFraction => config != null ? config.LowHealthFraction : 0.2f;

        private void Awake()
        {
            if (config == null) Debug.LogError("[PlayerHealth] no PlayerHealthConfig assigned; using GDD defaults.", this);
            _health = new PlayerHealthModel(config != null ? config.MaxHealth : 100, config != null ? config.TeaCharges : 2,
                config != null ? config.Tea : TeaSettings.Default);
            _life = new PlayerLifeModel(config != null ? config.Timings : LifeTimings.Default);
            _health.HealthChanged += RelayHealth;
            _health.TeaChanged += RelayTea;
            _invulnerable = () => _life.IsInvulnerable(Now);
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
            if (respawnOverride != null && _respawnOverride == null)
            {
                _respawnOverride = respawnOverride as IRespawnOverride;
                if (_respawnOverride == null)
                    Debug.LogError($"[PlayerHealth] {respawnOverride.name}: respawnOverride does not implement IRespawnOverride.", this);
            }
            if (dreamLoop != null && _dreamLoop == null)
            {
                _dreamLoop = dreamLoop as IDreamLoop;
                if (_dreamLoop == null)
                    Debug.LogError($"[PlayerHealth] {dreamLoop.name}: dreamLoop does not implement IDreamLoop.", this);
            }
        }

        /// <summary>Sets (or clears, with null) the level that gives the respawn point.</summary>
        public void SetRespawnOverride(IRespawnOverride source) => _respawnOverride = source;

        /// <summary>Sets (or clears, with null) the scene's dream loop (tests, builders).</summary>
        public void SetDreamLoop(IDreamLoop loop) => _dreamLoop = loop;

        /// <summary>How dark the screen is now for a dream wake, 0..1 (the screen fader reads it).</summary>
        public float ScreenDarkness => _life != null ? _life.ScreenDarkness(Now) : 0f;

        private void OnEnable()
        {
            if (combat != null)
            {
                combat.PlayerHit += OnPlayerHit;
                combat.StrikeLanded += OnStrikeLanded;
                combat.AddInvulnerability(_invulnerable);
            }
            if (input != null) input.TeaPressed += OnTeaPressed;
            if (sensor != null) sensor.HazardTouched += OnHazard;
        }

        private void OnDisable()
        {
            if (combat != null)
            {
                combat.PlayerHit -= OnPlayerHit;
                combat.StrikeLanded -= OnStrikeLanded;
                combat.RemoveInvulnerability(_invulnerable);
            }
            if (input != null) input.TeaPressed -= OnTeaPressed;
            if (sensor != null) sensor.HazardTouched -= OnHazard;
        }

        private void OnDestroy()
        {
            if (_health == null) return;
            _health.HealthChanged -= RelayHealth;
            _health.TeaChanged -= RelayTea;
        }

        private void RelayHealth(int current, int max) => HealthChanged?.Invoke(current, max);
        private void RelayTea(int charges, int max) => TeaChanged?.Invoke(charges, max);

        private void Update() => Step(Now);

        /// <summary>One frame at <paramref name="now"/> (Update; tests call it directly).</summary>
        public void Step(double now)
        {
            if (config != null)
            {
                _health.Tea = config.Tea; // live tuning
                _life.Timings = config.Timings;
            }
            if (_life.State != LifeState.Dying) _health.Tick(now); // a drink keeps healing during a hazard return
            switch (_life.Tick(now))
            {
                case LifeEvent.Respawned:
                    Respawn(_life.PendingRespawn);
                    break;
                case LifeEvent.DreamReset:
                    WakeInDream(_life.PendingRespawn);
                    break;
                case LifeEvent.ReturnedToSafeGround:
                    FinishHazardReturn(_life.PendingSafePoint);
                    break;
            }
            UpdateLook(now);
        }

        // ---------- Tea ----------

        private void OnTeaPressed() => PressTea(Now);

        /// <summary>
        /// Tea pressed at <paramref name="now"/>. Returns what happened. While an added lock holds (a dialogue) the press is
        /// dropped silently (<see cref="DrinkOutcome.IgnoredLocked"/>, no <see cref="DrinkDenied"/>, DEV-06 Q17).
        /// </summary>
        public DrinkOutcome PressTea(double now)
        {
            if (IsLockedExternally) return DrinkOutcome.IgnoredLocked;
            DrinkOutcome o = _health.TryDrink(now, CanDrink(now));
            if (o.Drank())
            {
                _life.StartDrink(now);
                Debug.Log($"[PlayerHealth] Tea: {_health.TeaCharges} left{(o == DrinkOutcome.DrankLast ? " (last)" : "")}.", this);
                Drank?.Invoke(o);
            }
            else
            {
                Debug.Log($"[PlayerHealth] Tea ignored: {o}.", this);
                DrinkDenied?.Invoke(o);
            }
            return o;
        }

        /// <summary>Q1: not while dying, returning, in a Strike / Counter, a roll / air-dash or a hard landing.</summary>
        private bool CanDrink(double now) =>
            _life.IsAlive && !_life.IsDrinking(now)
            && (strike == null || !strike.IsBusy)
            && (motor == null || !MotorBusy);

        private bool MotorBusy => motor.isActiveAndEnabled && motor.Config != null
                                  && (motor.IsDodging || motor.DodgePending || motor.CurrentAction == MovementAction.HardLanding);

        // ---------- damage ----------

        private void OnPlayerHit(JudgementRecord r, int damage)
        {
            if (!_life.IsAlive) return; // the director already filtered invulnerability; belt and braces
            ShakeCamera(CombatShakeRules.ForPlayerDamage(TakeDamage(damage, Now)));
        }

        private void OnStrikeLanded(IStrikeTarget target, StrikeOutcome outcome) =>
            ShakeCamera(CombatShakeRules.ForStrike(outcome));

        private void ShakeCamera(ShakeKind? kind)
        {
            if (kind.HasValue && gameCamera != null) gameCamera.Shake(kind.Value);
        }

        /// <summary>Damage that is not a pit or spikes (an enemy hit, the debug key). Kills at 0. Returns the health lost.</summary>
        public int TakeDamage(int amount, double now)
        {
            if (!_life.IsAlive) return 0;
            int lost = _health.Damage(amount, now);
            if (_health.IsDead) BeginDeath(now, diedToHazard: false, Feet);
            return lost;
        }

        /// <summary>
        /// Sets health to <paramref name="value"/> at once (the Prologue's falling beam, LD-01 spec E beat 7): ignores
        /// invulnerability, kept within 1..Max so it never kills, drops a running heal. Ignored (false) while dying or
        /// returning to SafeGround. No shake or sound: the caller plays them.
        /// </summary>
        public bool SetHealthScripted(int value) => _life.IsAlive && _health.SetHealth(value);

        private void OnHazard(HazardKind kind, Vector2 feet) => TouchHazard(kind, feet, Now);

        /// <summary>
        /// The body touched a pit or spikes at <paramref name="now"/>. Ignored while dying or returning. While invulnerable,
        /// spikes are ignored (config) and a pit takes no damage (a drink keeps healing) but still returns to SafeGround.
        /// </summary>
        public void TouchHazard(HazardKind kind, Vector2 feet, double now)
        {
            if (!_life.IsAlive) return;
            bool invulnerable = combat != null ? combat.IsPlayerInvulnerable : _life.IsInvulnerable(now);
            if (invulnerable && kind == HazardKind.Spikes && (config == null || config.InvulnerabilityBlocksSpikes)) return;

            Vector2 safe = rooms != null ? rooms.SafePointFor(feet) : feet;
            HazardHurt?.Invoke(kind);
            if (invulnerable)
            {
                Debug.Log($"[PlayerHealth] {kind} while invulnerable: no damage, back to SafeGround.", this);
            }
            else
            {
                int damage = config != null ? config.HazardDamage : 20;
                _health.Damage(damage, now);
                Debug.Log($"[PlayerHealth] {kind}: -{damage}, health {_health.Current}.", this);
                if (_health.IsDead)
                {
                    BeginDeath(now, diedToHazard: true, safe);
                    return;
                }
            }
            _life.BeginHazardReturn(now, safe);
            if (motor != null) motor.Freeze();
            if (strike != null) strike.CancelMove();
        }

        private Vector2 Feet => transform.position;

        private void BeginDeath(double now, bool diedToHazard, Vector2 safePoint)
        {
            Room room = rooms != null ? rooms.Current : null;
            Vector2? wake = _dreamLoop != null && _dreamLoop.TryGetWakePoint(out Vector2 w) ? w : (Vector2?)null;
            RespawnPlan plan = _respawnOverride != null && _respawnOverride.TryGetRespawnPoint(out Vector2 checkpoint)
                ? RespawnRules.Checkpoint(checkpoint)
                : RespawnRules.Decide(_health.TeaCharges, diedToHazard, Feet, safePoint,
                    room != null ? room.EntryPoint : Feet, wake);
            if (!_life.BeginDeath(now, plan)) return;
            _health.StopHealing();
            if (motor != null) motor.Freeze();
            if (strike != null) strike.CancelMove();
            if (combat != null)
            {
                combat.HoldNewCombosUntil(_life.EnemiesHeldUntil);
                combat.CancelEnemyAttacks();
            }
            Debug.Log($"[PlayerHealth] died ({(diedToHazard ? "hazard" : "hit")}); respawn {plan}.", this);
            Died?.Invoke();
        }

        private void Respawn(in RespawnPlan plan)
        {
            _health.RestoreFull();
            if (plan.ConsumesTea) _health.ConsumeCharge();
            if (plan.RefillsTea) _health.SetTeaCharges(_health.MaxTeaCharges);
            if (plan.ResetsRoom)
            {
                Room room = rooms != null ? rooms.Current : null;
                if (room != null) room.ResetRoom(combat);
            }
            if (plan.Moves && motor != null) motor.Teleport(plan.Position);
            else if (plan.Moves) transform.position = plan.Position;
            if (motor != null) motor.Unfreeze();
            if (gameCamera != null) gameCamera.CutToPlayer();
            Debug.Log($"[PlayerHealth] respawned: {plan}, Tea {_health.TeaCharges}.", this);
            Respawned?.Invoke(plan);
        }

        /// <summary>
        /// The black screen of a dream wake (DEV-14): the area is reset, then full health and full Tea (the maximum, with the
        /// teapot's charge), then the move to the Ash Shrine and a camera cut. Still frozen until the screen is light.
        /// </summary>
        private void WakeInDream(in RespawnPlan plan)
        {
            _dreamLoop?.WakeReset();
            _health.RefillAll();
            if (motor != null) motor.Teleport(plan.Position);
            else transform.position = plan.Position;
            if (rooms != null) rooms.UpdateRoom(plan.Position);
            if (gameCamera != null) gameCamera.CutToPlayer();
            Debug.Log($"[PlayerHealth] dream wake: area reset, at the Ash Shrine, Tea {_health.TeaCharges}.", this);
            DreamReset?.Invoke(plan);
        }

        private void FinishHazardReturn(Vector2 point)
        {
            if (motor != null) motor.Teleport(point);
            else transform.position = point;
            if (motor != null) motor.Unfreeze();
            if (gameCamera != null) gameCamera.CutToPlayer();
            ReturnedToSafeGround?.Invoke(point);
        }

        // ---------- debug / later systems ----------

        /// <summary>Full health and full Tea (the Shrine, DEV-12; the sandbox debug key).</summary>
        public void RefillAll() => _health.RefillAll();

        /// <summary>Sets the Tea charges left (sandbox debug key).</summary>
        public void SetTeaCharges(int charges) => _health.SetTeaCharges(charges);

        /// <summary>
        /// The state for the sandbox readout: "dead", "returning to SafeGround", "drinking", "healing", "normal", plus
        /// ", invulnerable x.x s" when it applies.
        /// </summary>
        public string StateText(double now)
        {
            if (_life.State == LifeState.Dying) return "dead";
            if (_life.State == LifeState.HazardReturn) return "returning to SafeGround";
            string s = _life.IsDrinking(now) ? "drinking" : _health.IsHealing ? "healing" : "normal";
            double inv = _life.InvulnerableRemaining(now);
            return inv > 0.0 ? $"{s}, invulnerable {inv:0.0} s" : s;
        }

        // ---------- placeholder look ----------

        private void UpdateLook(double now)
        {
            if (body == null) return;
            if (!_bodyColorKnown)
            {
                _bodyColor = body.color;
                _bodyColorKnown = true;
            }
            bool visible = true;
            Color color = _bodyColor;
            switch (_life.State)
            {
                case LifeState.Dying:
                    if (!_life.DreamResetDone) color = deadTint; // after the dream reset: standing at the Ash Shrine
                    break;
                case LifeState.HazardReturn:
                    visible = false;
                    break;
                default:
                    if (_life.InvulnerableRemaining(now) > 0.0)
                    {
                        float hz = _life.IsAppearing(now) ? appearingBlinkHz : invulnerableBlinkHz;
                        visible = Blink(now, hz);
                    }
                    break;
            }
            body.color = color;
            body.enabled = visible;
        }

        /// <summary>Square blink: on for the first half of each period.</summary>
        public static bool Blink(double now, float hz) => (now * hz) % 1.0 < 0.5;
    }
}
