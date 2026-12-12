using Sightless.Audio;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Dart Thrower (GDD 2.3, 2.4, 3.2, 3.5, 5.6): 25 health, throws a volley of three darts from 6-10 u (GDD 5.6); the
    /// answer is a Strike facing it, judged on the same GDD 2.4 table as Parry and Dodge.
    /// <list type="bullet">
    /// <item>Partial: the darts are cut down (<c>sfx_darts_cut_a</c>), Opening 0.6 s like any last hit (Q12).</item>
    /// <item>Perfect: <c>sfx_darts_cut_b</c>, then the darts fly back at 30 u/s (<see cref="DartReturnFlight"/>,
    /// <c>sfx_darts_return</c> panned from the centre to the thrower). Only when they arrive does the thrower
    /// take 15 damage and stagger 1.0 s (revealed, Stagger sound). Two Perfects kill it.</item>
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
