using Sightless.Audio;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Dart Thrower (GDD 2.3, 2.4, 3.2, 3.5, 5.6): 40 health, throws a volley of three darts from 6-10 u (GDD 5.6); the
    /// answer is a Strike facing it, judged on the same GDD 2.4 table as Parry and Dodge.
    /// <list type="bullet">
    /// <item>Partial: the darts are cut down (<c>sfx_darts_cut_a</c>), Opening 0.6 s like any last hit (Q12).</item>
    /// <item>Perfect: <c>sfx_darts_cut_b</c>, then the darts fly back at 30 u/s (<see cref="DartReturnFlight"/>,
    /// <c>sfx_darts_return</c> panned from the centre to the thrower). Only when they arrive does the thrower
    /// take 15 damage and stagger 1.0 s (revealed, Stagger sound). Three Perfects kill it.</item>
    /// <item>If it dies or is despawned during the flight, the flight is cancelled: no damage; the return sound
    /// already playing is left to finish (Q10).</item>
    /// </list>
    /// </summary>
    public sealed class DartThrower : RhythmEnemy
    {
        [Tooltip("The darts in flight (ART-05: vfx_dart_flight, drawn pointing right; flipped when they fly left). Optional.")]
        [OptionalReference]
        [SerializeField] private Transform dartVisual;

        private SpriteRenderer _dartRenderer;

        [Tooltip("The volley thrown at the Disciple (ART-05: vfx_dart_flight): shown from Tell 2 (the release frame) to T, " +
                 "flying straight from the hand to the Disciple; hidden at T whatever the result, and at once when the " +
                 "reflected darts show. Visual only. Optional.")]
        [OptionalReference]
        [SerializeField] private Transform thrownVisual;
        [Tooltip("Hand at the release frame, from the feet, facing right (u).")]
        [SerializeField] private Vector2 handOffset = new Vector2(0.75f, 0.95f);
        [Tooltip("Where the thrown darts reach on the Disciple, above its feet (u).")]
        [SerializeField, Min(0f)] private float targetHeight = 0.8f;

        private readonly System.Collections.Generic.List<IncomingAttack> _throws =
            new System.Collections.Generic.List<IncomingAttack>();
        private SpriteRenderer _thrownRenderer;

        private DartReturnFlight _flight;
        private Vector2 _flightFrom;
        private ScheduledCue _returnCue;
        private float _returnPanSign = 1f;

        /// <summary>The flight of the reflected darts (valid after Start).</summary>
        public DartReturnFlight Flight => _flight;

        protected override void Start()
        {
            base.Start();
            BuildFlight();
            ShowDarts(false);
            HideThrownDarts();
        }

        private void BuildFlight()
        {
            ReflectedDartsSettings s = Profile != null ? Profile.ReflectedDarts : ReflectedDartsSettings.GddDefault;
            _flight = new DartReturnFlight(s.Speed, s.LaunchDelaySeconds);
        }

        protected override void OnDisable()
        {
            if (_flight != null && _flight.IsActive)
            {
                _flight.Cancel();
                Debug.Log($"[DartThrower] {name} left the fight: the reflected darts do nothing.", this);
            }
            ShowDarts(false);
            HideThrownDarts();
            base.OnDisable();
        }

        protected override void Respawn()
        {
            base.Respawn();
            BuildFlight();
        }

        protected override void OnPerfect(in JudgementRecord r, bool isLastHit)
        {
            // The volley is cut down: nothing else of this attack comes. The Stagger waits for the darts.
            CancelLive();
            HideThrownDarts(); // the reflected darts take over
            Transform player = Combat.Player;
            _flightFrom = player != null ? (Vector2)player.position : Position;
            float distance = Vector2.Distance(_flightFrom, Position);
            // The Perfect is final at the press (T7): the darts leave the launch delay after it.
            _flight.Start(r.ResolvedAt, distance);
            ScheduleReturnSound(distance);
            Debug.Log($"[DartThrower] {name}: darts reflected, {distance:0.0} u, arriving in " +
                      $"{_flight.ArrivalTime - r.ResolvedAt:0.000} s.", this);
        }

        /// <summary>No new combo while its reflected darts fly back: their arrival staggers it (U1, two turns in a row).</summary>
        protected override bool CanStartCombo => _flight == null || !_flight.IsActive;

        protected override void Update()
        {
            base.Update();
            if (_flight == null) return;
            double now = Now;
            if (_flight.IsActive || _returnCue.IsValid) UpdateReturnPan(now);

            switch (_flight.Tick(now))
            {
                case DartFlightEvent.Launched:
                    ShowDarts(true);
                    break;
                case DartFlightEvent.Arrived:
                    ShowDarts(false);
                    _returnCue = default;
                    Arrive(_flight.ArrivalTime);
                    break;
            }
            if (_flight.IsActive && now >= _flight.LaunchTime) ShowDarts(true);
            MoveDarts(now);
            MoveThrownDarts(now);
        }

        /// <summary>
        /// Where the thrown volley is drawn at <paramref name="now"/>: on the straight line from <paramref name="from"/> (the
        /// hand) to <paramref name="to"/> (the Disciple), leaving at <paramref name="release"/> (Tell 2) and reaching it at
        /// <paramref name="active"/> (T). False (not drawn) before the release and from T on.
        /// </summary>
        public static bool ThrownDartsAt(double now, double release, double active, Vector2 from, Vector2 to,
            out Vector2 position)
        {
            position = from;
            if (now < release || now >= active) return false;
            double span = active - release;
            float k = span > 1e-6 ? (float)((now - release) / span) : 1f;
            position = Vector2.Lerp(from, to, k);
            return true;
        }

        /// <summary>
        /// The thrown volley (visual only): the attack whose release (T − Tell 2 offset) has come and whose T has not; cancelled
        /// attacks dropped; hidden while the reflected darts show, so the two are never drawn together.
        /// </summary>
        private void MoveThrownDarts(double now)
        {
            if (thrownVisual == null) return;
            for (int i = 0; i < LiveAttackCount; i++)
            {
                IncomingAttack a = LiveAttackAt(i);
                if (!_throws.Contains(a)) _throws.Add(a);
            }
            double offset = Attack != null ? Attack.Tell2OffsetSeconds : 0.0;
            bool shown = false;
            Vector2 at = default;
            bool left = false;
            bool reflectedShown = dartVisual != null && dartVisual.gameObject.activeSelf;
            for (int i = _throws.Count - 1; i >= 0; i--)
            {
                IncomingAttack a = _throws[i];
                if (a.IsCancelled || now >= a.ActiveTime)
                {
                    _throws.RemoveAt(i);
                    continue;
                }
                if (shown || reflectedShown) continue;
                int facing = FacingDirection;
                Vector2 from = Position + new Vector2(handOffset.x * facing, handOffset.y);
                Transform player = Combat != null ? Combat.Player : null;
                Vector2 to = player != null ? (Vector2)player.position + Vector2.up * targetHeight : from;
                if (ThrownDartsAt(now, a.ActiveTime - offset, a.ActiveTime, from, to, out at))
                {
                    shown = true;
                    left = FliesLeft(from, to);
                }
            }
            if (thrownVisual.gameObject.activeSelf != shown) thrownVisual.gameObject.SetActive(shown);
            if (!shown) return;
            thrownVisual.position = at;
            if (_thrownRenderer == null) _thrownRenderer = thrownVisual.GetComponent<SpriteRenderer>();
            if (_thrownRenderer != null) _thrownRenderer.flipX = left;
        }

        private void HideThrownDarts()
        {
            _throws.Clear();
            if (thrownVisual != null && thrownVisual.gameObject.activeSelf) thrownVisual.gameObject.SetActive(false);
        }

        private void Arrive(double t)
        {
            int damage = Profile.ReflectedDarts.Damage;
            Debug.Log($"[DartThrower] {name}: reflected darts hit for {damage}.", this);
            TakeDirectDamage(damage);
            if (IsAlive) BeginStagger(t, isLastHit: true);
        }

        private void ScheduleReturnSound(float distance)
        {
            ReflectedDartsSettings s = Profile.ReflectedDarts;
            CombatAudioConfig cfg = Combat.AudioConfig;
            AudioCueScheduler scheduler = Combat.Scheduler;
            if (scheduler == null || s.ReturnClip == null) return;
            Vector2 offset = Position - _flightFrom;
            SpatialAudioSettings spatial = cfg != null ? cfg.Spatial : SpatialAudioSettings.GddDefault;
            // Same low-pass floor as the Darts tells (GDD 3.3, S4).
            CueMix target = CombatFeedbackAudio.EnemyMix(spatial, cfg != null && cfg.SwapStereo, offset, s.ReturnVolumeDb,
                Attack != null ? Attack.MinTellLowPassHz : 0f);
            _returnPanSign = target.Pan;
            // Starts in the centre (the darts leave the player) and slides toward the thrower.
            _returnCue = scheduler.Schedule(s.ReturnClip, _flight.LaunchTime,
                new CueMix(0f, target.VolumeDb, target.LowpassHz));
        }

        /// <summary>Pan of the return sound at flight progress <paramref name="progress"/> (0 = player, 1 = thrower).</summary>
        public static float ReturnPan(float throwerPan, double progress) =>
            Mathf.Lerp(0f, throwerPan, Mathf.Clamp01((float)progress));

        private void UpdateReturnPan(double now)
        {
            AudioCueScheduler scheduler = Combat.Scheduler;
            if (scheduler == null || !_returnCue.IsValid) return;
            // Follow where the thrower is now (Q10), through the same GDD 3.3 pan law.
            CombatAudioConfig cfg = Combat.AudioConfig;
            if (cfg != null && Combat.Player != null)
            {
                Vector2 offset = Position - (Vector2)Combat.Player.position;
                _returnPanSign = CombatFeedbackAudio.EnemyMix(cfg.Spatial, cfg.SwapStereo, offset, 0f).Pan;
            }
            if (!scheduler.SetPan(_returnCue, ReturnPan(_returnPanSign, _flight.Progress(now))))
                _returnCue = default;
        }

        private void ShowDarts(bool visible)
        {
            if (dartVisual != null && dartVisual.gameObject.activeSelf != visible) dartVisual.gameObject.SetActive(visible);
        }

        private void MoveDarts(double now)
        {
            if (dartVisual == null || !_flight.IsActive) return;
            Vector2 to = FlightEnd(_flightFrom);
            Vector2 from = _flightFrom + Vector2.up * (BodyHeight * 0.5f);
            dartVisual.position = Vector2.Lerp(from, to, (float)_flight.Progress(now));
            if (_dartRenderer == null) _dartRenderer = dartVisual.GetComponent<SpriteRenderer>();
            if (_dartRenderer != null) _dartRenderer.flipX = FliesLeft(from, to);
        }

        /// <summary>True when darts going from <paramref name="from"/> to <paramref name="to"/> fly left (the sprite is flipped).</summary>
        public static bool FliesLeft(Vector2 from, Vector2 to) => to.x < from.x;

        /// <summary>
        /// Where the reflected darts' picture ends for a Disciple (feet) at <paramref name="playerFeet"/>: the front edge
        /// of the body (the side facing the Disciple), half the body high. Not the centre, so on a roof edge (LD-01 Prologue,
        /// fix 1 C) the line stays above the roof. The timing still uses the centre distance.
        /// </summary>
        public Vector2 FlightEnd(Vector2 playerFeet)
        {
            float front = playerFeet.x < Position.x ? -BodyHalfWidth : BodyHalfWidth;
            return Position + new Vector2(front, BodyHeight * 0.5f);
        }
    }
}
