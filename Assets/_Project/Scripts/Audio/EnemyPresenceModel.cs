using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>Which footstep surface an enemy stands on (GDD 3.3 enemy presence).</summary>
    public enum PresenceSurface
    {
        /// <summary>Anything that is not a one-way platform.</summary>
        Stone = 0,
        /// <summary>A one-way platform: a platform or a bridge.</summary>
        Wood = 1,
    }

    /// <summary>What one presence sound is.</summary>
    public enum PresenceKind
    {
        /// <summary>One footstep.</summary>
        Step = 0,
        /// <summary>A breath, while standing.</summary>
        Breath = 1,
        /// <summary>An armor rustle, while standing.</summary>
        Armor = 2,
    }

    /// <summary>One sound the model asks for: what, which variant of it, how much to detune.</summary>
    public readonly struct PresenceCue
    {
        /// <summary>Step, breath or armor.</summary>
        public readonly PresenceKind Kind;
        /// <summary>Surface of a step (Stone for the others).</summary>
        public readonly PresenceSurface Surface;
        /// <summary>Variant index in that kind's list, never the one played last for the same list.</summary>
        public readonly int Variant;
        /// <summary>Pitch multiplier (1 ± the variation).</summary>
        public readonly float Pitch;

        /// <summary>Creates a cue.</summary>
        public PresenceCue(PresenceKind kind, PresenceSurface surface, int variant, float pitch)
        {
            Kind = kind;
            Surface = surface;
            Variant = variant;
            Pitch = pitch;
        }
    }

    /// <summary>Tuning of <see cref="EnemyPresenceModel"/> (from <see cref="EnemyPresenceConfig"/>).</summary>
    public struct EnemyPresenceSettings
    {
        /// <summary>Distance walked per footstep (u).</summary>
        public float StepDistance;
        /// <summary>Shortest wait between two standing sounds (s).</summary>
        public float IdleMinSeconds;
        /// <summary>Longest wait between two standing sounds (s).</summary>
        public float IdleMaxSeconds;
        /// <summary>Distance from the player at which an enemy is no longer heard (u).</summary>
        public float AudibleDistance;
        /// <summary>Distance at which the fade-out to <see cref="AudibleDistance"/> begins (u).</summary>
        public float FadeStartDistance;
        /// <summary>Pitch variation, ± this fraction (0.04 = ±4 %).</summary>
        public float PitchVariation;
        /// <summary>The body counts as still this long after its last step (s): the AI moves it in frame steps.</summary>
        public float WalkHoldSeconds;
        /// <summary>Variants per list: stone steps, wood steps, breaths, armors.</summary>
        public int StoneVariants, WoodVariants, BreathVariants, ArmorVariants;

        /// <summary>The AUD-04 values with 4 + 4 steps, 2 breaths and 2 armors.</summary>
        public static EnemyPresenceSettings Default => new EnemyPresenceSettings
        {
            StepDistance = 0.9f, IdleMinSeconds = 1.5f, IdleMaxSeconds = 3f, AudibleDistance = 14f, FadeStartDistance = 12f,
            PitchVariation = 0.04f, WalkHoldSeconds = 0.15f, StoneVariants = 4, WoodVariants = 4, BreathVariants = 2,
            ArmorVariants = 2,
        };
    }

    /// <summary>What the enemy did this frame, as the model needs it.</summary>
    public struct EnemyPresenceInput
    {
        /// <summary>Game clock (s).</summary>
        public double Now;
        /// <summary>Distance the body moved since the last tick (u, ≥ 0). 0 for a teleport (reset, respawn).</summary>
        public float Moved;
        /// <summary>True from its Tell 1 until the attack or combo is over, during Stagger or an Opening, held or dead.</summary>
        public bool Silent;
        /// <summary>What it stands on.</summary>
        public PresenceSurface Surface;
    }

    /// <summary>
    /// Enemy presence (GDD 3.3, mix priority 3), plain C#: when an enemy is heard and which sound. While walking, one footstep
    /// per <see cref="EnemyPresenceSettings.StepDistance"/> walked, so a faster enemy steps faster (patrol 1.5 u/s ≈ 0.6 s,
    /// chase 3.5 u/s ≈ 0.26 s). While standing (not walking, not silent), a breath or an armor rustle every 1.5–3 s. Silent
    /// means nothing, and starts a new wait afterwards. Variants never repeat per list (<see cref="VariantPicker"/>).
    /// Randomness comes from the caller's <c>random01</c>, so a test fixes it.
    /// </summary>
    public sealed class EnemyPresenceModel
    {
        private const int MAX_CUES_PER_TICK = 4;

        private readonly Func<float> _random01;
        private int _lastStone = -1, _lastWood = -1, _lastBreath = -1, _lastArmor = -1;
        private float _walked;
        private double _lastMoveTime = double.NegativeInfinity;
        private double _nextIdle = double.NaN;

        /// <summary>Tuning; may be replaced live.</summary>
        public EnemyPresenceSettings Settings;

        /// <summary>Creates a model. <paramref name="random01"/> returns numbers in 0..1.</summary>
        public EnemyPresenceModel(EnemyPresenceSettings settings, Func<float> random01)
        {
            Settings = settings;
            _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        }

        /// <summary>When the next standing sound is due (game clock), or NaN when none is waiting.</summary>
        public double NextIdleTime => _nextIdle;

        /// <summary>Forgets what was walked and waited (enemy reset, enabled again).</summary>
        public void Reset()
        {
            _walked = 0f;
            _lastMoveTime = double.NegativeInfinity;
            _nextIdle = double.NaN;
        }

        /// <summary>One frame. Appends the sounds due to <paramref name="cues"/> (at most a few) and returns how many.</summary>
        public int Tick(in EnemyPresenceInput input, List<PresenceCue> cues)
        {
            int before = cues.Count;
            if (input.Silent)
            {
                Reset();
                return 0;
            }

            if (input.Moved > 0f) _lastMoveTime = input.Now;
            bool walking = input.Now - _lastMoveTime <= Settings.WalkHoldSeconds;

            if (walking)
            {
                _nextIdle = double.NaN;
                _walked += input.Moved;
                float step = Mathf.Max(Settings.StepDistance, 0.01f);
                while (_walked >= step && cues.Count - before < MAX_CUES_PER_TICK)
                {
                    _walked -= step;
                    cues.Add(Step(input.Surface));
                }
                if (_walked >= step) _walked = 0f; // a huge jump: drop the rest rather than burst
                return cues.Count - before;
            }

            _walked = 0f;
            if (double.IsNaN(_nextIdle))
            {
                _nextIdle = input.Now + IdleWait();
                return 0;
            }
            if (input.Now >= _nextIdle)
            {
                cues.Add(Idle());
                _nextIdle = input.Now + IdleWait();
            }
            return cues.Count - before;
        }

        private double IdleWait() =>
            Mathf.Lerp(Settings.IdleMinSeconds, Mathf.Max(Settings.IdleMinSeconds, Settings.IdleMaxSeconds), _random01());

        private PresenceCue Step(PresenceSurface surface)
        {
            int variant = surface == PresenceSurface.Wood
                ? PickIndex(Settings.WoodVariants, ref _lastWood)
                : PickIndex(Settings.StoneVariants, ref _lastStone);
            return new PresenceCue(PresenceKind.Step, surface, variant, Pitch());
        }

        private PresenceCue Idle()
        {
            bool breath = _random01() < 0.5f;
            return breath
                ? new PresenceCue(PresenceKind.Breath, PresenceSurface.Stone, PickIndex(Settings.BreathVariants, ref _lastBreath), Pitch())
                : new PresenceCue(PresenceKind.Armor, PresenceSurface.Stone, PickIndex(Settings.ArmorVariants, ref _lastArmor), Pitch());
        }

        private int PickIndex(int count, ref int last)
        {
            int index = VariantPicker.Next(count, last, _random01());
            if (index >= 0) last = index;
            return index;
        }

        private float Pitch() => 1f + (_random01() * 2f - 1f) * Settings.PitchVariation;

        /// <summary>
        /// Amplitude factor of the distance cut: 1 up to <see cref="EnemyPresenceSettings.FadeStartDistance"/>, falling
        /// linearly to 0 at <see cref="EnemyPresenceSettings.AudibleDistance"/> (12 → 14 u), 0 beyond.
        /// </summary>
        public static float DistanceFade(float distance, in EnemyPresenceSettings s)
        {
            if (distance >= s.AudibleDistance) return 0f;
            if (distance <= s.FadeStartDistance) return 1f;
            float span = s.AudibleDistance - s.FadeStartDistance;
            return span <= 0f ? 0f : Mathf.Clamp01((s.AudibleDistance - distance) / span);
        }

        /// <summary>The fade as dB (−∞ is returned as −80 dB), added to the base level and the GDD 3.3 distance law.</summary>
        public static float DistanceFadeDb(float distance, in EnemyPresenceSettings s)
        {
            float f = DistanceFade(distance, s);
            return f <= 0.0001f ? -80f : 20f * Mathf.Log10(f);
        }

        /// <summary>True while a sound at <paramref name="distance"/> can be heard at all (inside the cut).</summary>
        public static bool IsAudible(float distance, in EnemyPresenceSettings s) => distance < s.AudibleDistance;
    }
}
