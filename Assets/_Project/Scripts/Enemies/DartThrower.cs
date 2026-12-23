using Sightless.Audio;
using Sightless.Combat;
using Sightless.Core;
using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Dart Thrower (GDD 2.3, 2.4, 3.2, 3.5, 5.6; DEV-28): 40 health, combos of 1–3 throws 0.6 s apart, each a volley of
    /// three darts from 6-10 u; the answer is a Parry facing it, like every ordinary attack. The first throw is aimed at
    /// the player's place at Tell 1, each later one where the player stands when the throw before it lands.
    /// <list type="bullet">
    /// <item>Partial: the volley is knocked down (<c>sfx_darts_cut_a</c>), not sent back; Opening 0.6 s on the last throw.</item>
    /// <item>Perfect: <c>sfx_darts_cut_b</c>, then the volley of that throw flies back at 30 u/s (<see cref="DartReflections"/>,
    /// <c>sfx_darts_return</c> panned from the centre to the thrower) and the combo goes on. When it arrives the thrower
    /// takes 15 damage; only the volley of the last throw also staggers it 1.0 s (revealed, Stagger sound). Three
    /// reflected volleys kill it.</item>
    /// <item>If it dies or is despawned during a flight, every flight is cancelled: no damage; return sounds already
    /// playing are left to finish (Q10).</item>
    /// </list>
    /// </summary>
    public class DartThrower : RhythmEnemy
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

        private DartReflections _reflections;
        private readonly System.Collections.Generic.Dictionary<DartReturnFlight, (Vector2 from, ScheduledCue cue)> _flights =
            new System.Collections.Generic.Dictionary<DartReturnFlight, (Vector2, ScheduledCue)>();
        private readonly System.Collections.Generic.List<DartArrival> _arrived =
            new System.Collections.Generic.List<DartArrival>();
        private readonly System.Collections.Generic.List<DartReturnFlight> _ended =
            new System.Collections.Generic.List<DartReturnFlight>();

        /// <summary>The reflected volleys on their way (valid after Start).</summary>
        public DartReflections Reflections => _reflections;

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
            _reflections?.CancelAll();
            _reflections = new DartReflections(s.Speed, s.LaunchDelaySeconds);
            _flights.Clear();
        }

        protected override void OnDisable()
        {
            if (_reflections != null && _reflections.IsActive)
            {
                _reflections.CancelAll();
                _flights.Clear();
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

        /// <summary>
        /// True when a Perfect on <paramref name="attack"/> sends the darts back. Default: always. The Gatekeeper (DEV-15)
        /// mixes darts with blades in one combo and reflects only the darts.
        /// </summary>
        protected virtual bool ReflectsPerfectOn(IncomingAttack attack) => true;

        /// <summary>True when <paramref name="attack"/> is drawn as a thrown volley (the Gatekeeper: its Darts hits only).</summary>
        protected virtual bool IsThrownAttack(IncomingAttack attack) => true;

        protected override void OnPerfect(in JudgementRecord r, bool isLastHit)
        {
            if (!ReflectsPerfectOn(r.Attack))
            {
                base.OnPerfect(r, isLastHit);
                return;
            }
            // The volley of this throw is sent back; the rest of the combo still comes (DEV-28). The Stagger, on the last
            // throw only, waits for the darts.
            HideThrownDarts(); // the reflected darts take over
            Transform player = Combat.Player;
            Vector2 from = player != null ? (Vector2)player.position : Position;
            float distance = Vector2.Distance(from, Position);
            // The Perfect is final at the press (T7): the darts leave the launch delay after it.
            DartReturnFlight flight = _reflections.Reflect(r.ResolvedAt, distance, isLastHit);
            _flights[flight] = (from, ScheduleReturnSound(flight, from));
            Debug.Log($"[DartThrower] {name}: darts reflected, {distance:0.0} u, arriving in " +
                      $"{flight.ArrivalTime - r.ResolvedAt:0.000} s" + (isLastHit ? " (last throw: Stagger)." : "."), this);
        }

        /// <summary>No new combo while reflected darts fly back: the last throw's arrival staggers it (U1, two turns in a row).</summary>
        protected override bool CanStartCombo => _reflections == null || !_reflections.IsActive;

        protected override void Update()
        {
            base.Update();
            if (_reflections == null) return;
            double now = Now;
            UpdateReturnPans(now);

            _arrived.Clear();
            _reflections.Tick(now, _arrived);
            _ended.Clear();
            foreach (DartReturnFlight f in _flights.Keys)
                if (!f.IsActive) _ended.Add(f);
            foreach (DartReturnFlight f in _ended) _flights.Remove(f);
            foreach (DartArrival a in _arrived)
            {
                Arrive(a);
                if (_reflections == null || !isActiveAndEnabled) break; // killed by these darts
            }
            DartReturnFlight latest = _reflections != null ? _reflections.Latest : null;
            ShowDarts(latest != null && now >= latest.LaunchTime);
            MoveDarts(now, latest);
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
                if (IsThrownAttack(a) && !_throws.Contains(a)) _throws.Add(a);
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

        private void Arrive(in DartArrival a)
        {
            int damage = Profile.ReflectedDarts.Damage;
            Debug.Log($"[DartThrower] {name}: reflected darts hit for {damage}" + (a.LastThrow ? " (last throw)." : "."), this);
            TakeDirectDamage(damage);
            // The last throw staggers; an earlier one (a boss's flinch, DEV-15) is handled by the profile: an ordinary
            // enemy only blocks it.
            if (IsAlive) BeginStagger(a.Time, a.LastThrow);
        }

        private ScheduledCue ScheduleReturnSound(DartReturnFlight flight, Vector2 from)
        {
            ReflectedDartsSettings s = Profile.ReflectedDarts;
            CombatAudioConfig cfg = Combat.AudioConfig;
            AudioCueScheduler scheduler = Combat.Scheduler;
            if (scheduler == null || s.ReturnClip == null) return default;
            Vector2 offset = Position - from;
            SpatialAudioSettings spatial = cfg != null ? cfg.Spatial : SpatialAudioSettings.GddDefault;
            // Same low-pass floor as the Darts tells (GDD 3.3, S4).
            CueMix target = CombatFeedbackAudio.EnemyMix(spatial, cfg != null && cfg.SwapStereo, offset, s.ReturnVolumeDb,
                Attack != null ? Attack.MinTellLowPassHz : 0f);
            // Starts in the centre (the darts leave the player) and slides toward the thrower.
            return scheduler.Schedule(s.ReturnClip, flight.LaunchTime, new CueMix(0f, target.VolumeDb, target.LowpassHz), CueRoute.Tells);
        }

        /// <summary>Pan of the return sound at flight progress <paramref name="progress"/> (0 = player, 1 = thrower).</summary>
        public static float ReturnPan(float throwerPan, double progress) =>
            Mathf.Lerp(0f, throwerPan, Mathf.Clamp01((float)progress));

        private void UpdateReturnPans(double now)
        {
            AudioCueScheduler scheduler = Combat.Scheduler;
            CombatAudioConfig cfg = Combat.AudioConfig;
            if (scheduler == null || cfg == null || Combat.Player == null) return;
            // Follow where the thrower is now (Q10), through the same GDD 3.3 pan law.
            Vector2 offset = Position - (Vector2)Combat.Player.position;
            float panSign = CombatFeedbackAudio.EnemyMix(cfg.Spatial, cfg.SwapStereo, offset, 0f).Pan;
            foreach (System.Collections.Generic.KeyValuePair<DartReturnFlight, (Vector2 from, ScheduledCue cue)> kv in _flights)
                if (kv.Value.cue.IsValid) scheduler.SetPan(kv.Value.cue, ReturnPan(panSign, kv.Key.Progress(now)));
        }

        private void ShowDarts(bool visible)
        {
            if (dartVisual != null && dartVisual.gameObject.activeSelf != visible) dartVisual.gameObject.SetActive(visible);
        }

        private void MoveDarts(double now, DartReturnFlight flight)
        {
            if (dartVisual == null || flight == null || !_flights.TryGetValue(flight, out var f)) return;
            Vector2 to = FlightEnd(f.from);
            Vector2 from = f.from + Vector2.up * (BodyHeight * 0.5f);
            dartVisual.position = Vector2.Lerp(from, to, (float)flight.Progress(now));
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
