using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// The enemy presence sounds (AUD-04, GDD 3.3, mix priority 3) of one <see cref="RhythmEnemy"/>: its footsteps while it walks
    /// (one per 0.9 u, stone, or wood on a one-way platform or in a wood <see cref="SurfaceZone"/>, see <see cref="SurfaceProbe"/>), a breath or an armor rustle every 1.5–3 s while it stands.
    /// Silent from its Tell 1 until its attack or combo is over (and its recovery), during Stagger and Opening, while held and
    /// once dead. Panned and attenuated with the law of the tells (<see cref="CueSpatializer"/>, swap-channels setting through
    /// the scheduler), not heard beyond 14 u (fades from 12 u). Plays on the Effects group, so a hit muffles it.
    /// The timing and variants are <see cref="EnemyPresenceModel"/>; this component only feeds it what the enemy did.
    /// Not on the Prologue enemies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyPresenceAudio : MonoBehaviour
    {
        [SerializeField] private RhythmEnemy enemy;
        [SerializeField] private EnemyPresenceConfig config;

        private readonly List<PresenceCue> _cues = new List<PresenceCue>(4);
        private readonly SurfaceProbe _surface = new SurfaceProbe();
        private EnemyPresenceModel _model;
        private System.Random _rng;
        private float _lastX;
        private bool _hasLastX;

        /// <summary>Wires the component from code (Editor tool, tests).</summary>
        public void Configure(RhythmEnemy target, EnemyPresenceConfig presenceConfig)
        {
            enemy = target;
            config = presenceConfig;
            _model = null;
        }

        /// <summary>The model, once the component has run (tests).</summary>
        public EnemyPresenceModel Model => _model;

        private void Awake()
        {
            if (enemy == null) enemy = GetComponent<RhythmEnemy>();
        }

        private void OnEnable()
        {
            _hasLastX = false;
            _model?.Reset();
        }

        private void Update()
        {
            if (enemy == null || config == null) return;
            CombatDirector combat = enemy.Director;
            AudioCueScheduler scheduler = combat != null ? combat.Scheduler : null;
            if (scheduler == null) return;

            _rng ??= new System.Random(unchecked(name.GetHashCode() * 7919 + 17));
            _model ??= new EnemyPresenceModel(config.ToSettings(), () => (float)_rng.NextDouble());
            _model.Settings = config.ToSettings();

            float x = transform.position.x;
            float moved = _hasLastX ? Mathf.Abs(x - _lastX) : 0f;
            _lastX = x;
            _hasLastX = true;
            if (moved < config.WalkMinStep || moved > config.WalkMaxStep) moved = 0f; // noise, or a teleport

            double now = enemy.GameTime;
            _cues.Clear();
            var input = new EnemyPresenceInput
            {
                Now = now, Moved = moved, Silent = IsSilent(now), Surface = PresenceSurface.Stone,
            };
            // The surface only matters at the moment of a step: probe it lazily, once per frame at most.
            if (moved > 0f) input.Surface = _surface.At(transform.position);
            if (_model.Tick(input, _cues) == 0) return;

            Transform player = combat.Player;
            Vector2 offset = player != null ? (Vector2)(transform.position - player.position) : Vector2.right;
            CombatAudioConfig audioConfig = combat.AudioConfig;
            SpatialAudioSettings spatial = audioConfig != null ? audioConfig.Spatial : SpatialAudioSettings.GddDefault;
            bool swap = audioConfig != null && audioConfig.SwapStereo;
            EnemyPresenceSettings settings = _model.Settings;
            float distance = offset.magnitude;
            if (!EnemyPresenceModel.IsAudible(distance, settings)) return; // beyond the 14 u cut

            foreach (PresenceCue cue in _cues)
            {
                AudioClip clip = config.ClipOf(cue);
                if (clip == null) continue;
                float volumeDb = config.VolumeDbOf(cue.Kind) + EnemyPresenceModel.DistanceFadeDb(distance, settings);
                CueMix mix = CombatFeedbackAudio.EnemyMix(spatial, swap, offset, volumeDb);
                scheduler.PlayNow(clip, new CueMix(mix.Pan, mix.VolumeDb, mix.LowpassHz, cue.Pitch), CueRoute.Effects);
            }
        }

        /// <summary>
        /// True from its Tell 1 (a planned or live attack) to the end of its recovery, while staggered or open, held or dead.
        /// </summary>
        private bool IsSilent(double now)
        {
            if (!enemy.IsAlive || enemy.IsHeld) return true;
            EnemyVulnerability v = enemy.Vulnerability;
            if (v != null && v.StateAt(now) != VulnerabilityState.Normal) return true;
            if (enemy.LiveAttackCount > 0) return true;
            if (!double.IsNaN(enemy.Tell1PreviewStart) && now < enemy.Tell1PreviewStart + enemy.LeadTimeSeconds) return true;
            return now < enemy.LastPlannedActiveTime + config.SilentTailSeconds;
        }
    }
}
