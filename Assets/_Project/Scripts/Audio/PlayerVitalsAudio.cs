using System.Collections.Generic;
using Sightless.Player;
using Sightless.World;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>One of the Disciple's health sounds.</summary>
    public enum PlayerSound
    {
        /// <summary>Tea drunk.</summary>
        TeaDrink,
        /// <summary>The last charge: empty flask (after the drink).</summary>
        FlaskEmpty,
        /// <summary>A Tea press that does nothing.</summary>
        TeaDenied,
        /// <summary>Death.</summary>
        Death,
        /// <summary>One low-health heartbeat.</summary>
        Heartbeat,
        /// <summary>Waking at the Ash Shrine (DEV-14).</summary>
        DreamWake,
        /// <summary>Touching spikes (DEV-14).</summary>
        SpikesHit,
        /// <summary>Falling into a pit (DEV-14).</summary>
        PitFall,
    }

    /// <summary>
    /// The sound half of the HUD (GDD 2.6, 3.4; DEV-08 spec C): Tea drink, empty flask on the last charge, "no" for a Tea
    /// press that does nothing, death, the dream wake bell (DEV-14), and the heartbeat while health is low (<see cref="HeartbeatModel"/>). All centred
    /// (pan 0), played through the shared <see cref="AudioCueScheduler"/>. The recovery bell of the orange health is DEV-24.
    /// </summary>
    public sealed class PlayerVitalsAudio : MonoBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerSoundsConfig config;
        [SerializeField] private AudioCueScheduler scheduler;

        private readonly HeartbeatModel _heartbeat = new HeartbeatModel();
        private readonly List<PlayerSound> _scratch = new List<PlayerSound>();
        private ScheduledCue _nextBeat;

        /// <summary>The heartbeat state (diagnostics, readout).</summary>
        public bool HeartbeatOn => _heartbeat.IsBeating;

        /// <summary>The sounds of a Tea press: drink (+ empty flask on the last charge), or "no" when it did nothing.</summary>
        public static void SoundsFor(DrinkOutcome outcome, List<PlayerSound> output)
        {
            output.Clear();
            switch (outcome)
            {
                case DrinkOutcome.Drank:
                    output.Add(PlayerSound.TeaDrink);
                    break;
                case DrinkOutcome.DrankLast:
                    output.Add(PlayerSound.TeaDrink);
                    output.Add(PlayerSound.FlaskEmpty);
                    break;
                case DrinkOutcome.IgnoredLocked:
                    break; // dropped like any key while a dialogue locks (DEV-06 Q17)
                default:
                    output.Add(PlayerSound.TeaDenied);
                    break;
            }
        }

        private void OnEnable()
        {
            if (health == null) return;
            health.Drank += OnTea;
            health.DrinkDenied += OnTea;
            health.Died += OnDied;
            health.DreamReset += OnDreamReset;
            health.HazardHurt += OnHazard;
        }

        private void OnDisable()
        {
            if (health == null) return;
            health.Drank -= OnTea;
            health.DrinkDenied -= OnTea;
            health.Died -= OnDied;
            health.DreamReset -= OnDreamReset;
            health.HazardHurt -= OnHazard;
            StopHeartbeat();
        }

        private void OnTea(DrinkOutcome outcome)
        {
            SoundsFor(outcome, _scratch);
            foreach (PlayerSound s in _scratch) Play(s);
        }

        private void OnDied()
        {
            StopHeartbeat();
            Play(PlayerSound.Death);
        }

        private void OnDreamReset(RespawnPlan plan) => Play(PlayerSound.DreamWake);

        /// <summary>The sound of a pit or spikes taking effect (DEV-14 Q5): two clearly different sounds.</summary>
        public static PlayerSound SoundFor(HazardKind kind) => kind == HazardKind.Spikes ? PlayerSound.SpikesHit : PlayerSound.PitFall;

        private void OnHazard(HazardKind kind) => Play(SoundFor(kind));

        private void Update()
        {
            if (health == null || config == null || scheduler == null || health.Model == null) return;
            _heartbeat.IntervalSeconds = config.HeartbeatIntervalSeconds;
            PlayerHealthModel m = health.Model;
            bool beat = health.Life.IsAlive
                        && HeartbeatModel.ShouldBeat(m.Current, m.Max, health.LowHealthFraction, !m.IsDead);
            if (!beat)
            {
                StopHeartbeat();
                return;
            }
            double now = scheduler.Clock.Now;
            if (_heartbeat.TryNextBeat(now, true, config.HeartbeatLookaheadSeconds, out double t))
                _nextBeat = scheduler.Schedule(config.HeartbeatClip, t, new CueMix(0f, config.HeartbeatVolumeDb), CueRoute.Effects);
        }

        private void StopHeartbeat()
        {
            if (_heartbeat.IsBeating && scheduler != null) scheduler.Cancel(_nextBeat); // a beat not started yet
            _heartbeat.TryNextBeat(0.0, false, 0.0, out _);
            _nextBeat = default;
        }

        private void Play(PlayerSound sound)
        {
            if (config == null || scheduler == null) return;
            switch (sound)
            {
                case PlayerSound.TeaDrink:
                    scheduler.PlayNow(config.TeaDrinkClip, new CueMix(0f, config.TeaDrinkVolumeDb));
                    break;
                case PlayerSound.FlaskEmpty:
                    scheduler.PlayAfter(config.FlaskEmptyClip, config.FlaskEmptyDelaySeconds,
                        new CueMix(0f, config.FlaskEmptyVolumeDb));
                    break;
                case PlayerSound.TeaDenied:
                    scheduler.PlayNow(config.TeaDeniedClip, new CueMix(0f, config.TeaDeniedVolumeDb));
                    break;
                case PlayerSound.Death:
                    scheduler.PlayNow(config.DeathClip, new CueMix(0f, config.DeathVolumeDb));
                    break;
                case PlayerSound.SpikesHit:
                    scheduler.PlayNow(config.SpikesHitClip, new CueMix(0f, config.SpikesHitVolumeDb));
                    break;
                case PlayerSound.PitFall:
                    scheduler.PlayNow(config.PitFallClip, new CueMix(0f, config.PitFallVolumeDb));
                    break;
                case PlayerSound.DreamWake:
                    scheduler.PlayNow(config.DreamWakeClip, new CueMix(0f, config.DreamWakeVolumeDb));
                    break;
            }
        }
    }
}
