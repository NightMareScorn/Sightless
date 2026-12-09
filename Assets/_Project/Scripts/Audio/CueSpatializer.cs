using System;
using UnityEngine;

namespace Sightless.Audio
{
    /// <summary>
    /// Direction and distance rules of GDD 3.3 as tunable numbers. Defaults are the GDD values.
    /// </summary>
    [Serializable]
    public struct SpatialAudioSettings
    {
        [Tooltip("Minimum |pan| of an enemy cue: attacks are never centred. GDD 3.3: 0.6.")]
        [SerializeField, Range(0f, 1f)] private float minPan;
        [Tooltip("Pan added as |dx| grows to panFullDistance. GDD 3.3: 0.4.")]
        [SerializeField, Range(0f, 1f)] private float panRange;
        [Tooltip("|dx| (units) at which pan reaches minPan + panRange. GDD 3.3: 8.")]
        [SerializeField, Min(0.01f)] private float panFullDistance;
        [Tooltip("Distance (units) up to which a cue is at full volume / unfiltered. GDD 3.3: 2.")]
        [SerializeField, Min(0f)] private float nearDistance;
        [Tooltip("Distance (units) at which attenuation and filtering reach their maximum. GDD 3.3: 12.")]
        [SerializeField, Min(0.01f)] private float farDistance;
        [Tooltip("Gain at farDistance (dB). GDD 3.3: -12.")]
        [SerializeField, Range(-60f, 0f)] private float farGainDb;
        [Tooltip("Low-pass cutoff at nearDistance (Hz). GDD 3.3: 22000.")]
        [SerializeField, Range(500f, 22000f)] private float nearCutoffHz;
        [Tooltip("Low-pass cutoff at farDistance (Hz). GDD 3.3: 2000.")]
        [SerializeField, Range(100f, 22000f)] private float farCutoffHz;

        /// <summary>Creates a settings value.</summary>
        public SpatialAudioSettings(float minPan, float panRange, float panFullDistance, float nearDistance,
            float farDistance, float farGainDb, float nearCutoffHz, float farCutoffHz)
        {
            this.minPan = minPan;
            this.panRange = panRange;
            this.panFullDistance = panFullDistance;
            this.nearDistance = nearDistance;
            this.farDistance = farDistance;
            this.farGainDb = farGainDb;
            this.nearCutoffHz = nearCutoffHz;
            this.farCutoffHz = farCutoffHz;
        }

        /// <summary>GDD 3.3 values.</summary>
        public static SpatialAudioSettings GddDefault => new SpatialAudioSettings(0.6f, 0.4f, 8f, 2f, 12f, -12f, 22000f, 2000f);

        /// <summary>Minimum |pan|.</summary>
        public float MinPan => minPan;
        /// <summary>Pan growth range.</summary>
        public float PanRange => panRange;
        /// <summary>|dx| for full pan.</summary>
        public float PanFullDistance => panFullDistance;
        /// <summary>Near distance.</summary>
        public float NearDistance => nearDistance;
        /// <summary>Far distance.</summary>
        public float FarDistance => farDistance;
        /// <summary>Far gain (dB).</summary>
        public float FarGainDb => farGainDb;
        /// <summary>Near cutoff (Hz).</summary>
        public float NearCutoffHz => nearCutoffHz;
        /// <summary>Far cutoff (Hz).</summary>
        public float FarCutoffHz => farCutoffHz;
    }

    /// <summary>
    /// Pure GDD 3.3 maths for enemy cues. Stateless, unit-tested.
    /// </summary>
    public static class CueSpatializer
    {
        /// <summary>
        /// GDD 3.3: pan = sign(dx) × (minPan + panRange × min(|dx| / panFullDistance, 1)).
        /// dx = enemy.x - player.x (units). dx = 0 has no sign, so <paramref name="signWhenZero"/>
        /// (the attack's side) is used: an attack is never centred.
        /// </summary>
        public static float Pan(float dx, int signWhenZero, in SpatialAudioSettings s)
        {
            float sign = dx < 0f ? -1f : dx > 0f ? 1f : (signWhenZero < 0 ? -1f : 1f);
            float t = Mathf.Min(Mathf.Abs(dx) / s.PanFullDistance, 1f);
            return Mathf.Clamp(sign * (s.MinPan + s.PanRange * t), -1f, 1f);
        }

        /// <summary>0 at or below nearDistance, 1 at or beyond farDistance, linear between.</summary>
        public static float DistanceFactor(float distance, in SpatialAudioSettings s)
        {
            float span = s.FarDistance - s.NearDistance;
            if (span <= 0f) return distance <= s.NearDistance ? 0f : 1f;
            return Mathf.Clamp01((distance - s.NearDistance) / span);
        }

        /// <summary>
        /// GDD 3.3: 0 dB at &lt;= 2 u down to -12 dB at 12 u. The GDD gives only the end points;
        /// interpolation is linear in dB (implementation choice).
        /// </summary>
        public static float GainDb(float distance, in SpatialAudioSettings s) =>
            Mathf.Lerp(0f, s.FarGainDb, DistanceFactor(distance, s));

        /// <summary>
        /// GDD 3.3: low-pass 22 kHz at &lt;= 2 u down to 2 kHz at 12 u. Interpolated geometrically
        /// (linear in octaves), which sounds even; the GDD gives only the end points.
        /// </summary>
        public static float CutoffHz(float distance, in SpatialAudioSettings s)
        {
            float t = DistanceFactor(distance, s);
            return s.NearCutoffHz * Mathf.Pow(s.FarCutoffHz / s.NearCutoffHz, t);
        }

        /// <summary>dB to linear amplitude.</summary>
        public static float DbToLinear(float db) => Mathf.Pow(10f, db / 20f);

        /// <summary>
        /// GDD 3.3 (DEV-07 S4): the distance low-pass never goes below <paramref name="minCutoffHz"/>, so it cannot
        /// swallow the band a tell is recognised by (Darts 10 kHz, Spear 5 kHz). 0 = no floor.
        /// </summary>
        public static float CutoffHz(float distance, in SpatialAudioSettings s, float minCutoffHz) =>
            Mathf.Max(CutoffHz(distance, s), minCutoffHz);

        /// <summary>
        /// Full mix for an enemy cue at horizontal offset dx and distance (units). The low-pass is floored at
        /// <paramref name="minCutoffHz"/> (0 = the plain GDD 3.3 curve); the volume still drops with distance.
        /// </summary>
        public static CueMix ForEnemy(float dx, float distance, int signWhenZero, in SpatialAudioSettings s,
            float baseVolumeDb = 0f, float pitch = 1f, float minCutoffHz = 0f) =>
            new CueMix(Pan(dx, signWhenZero, s), baseVolumeDb + GainDb(distance, s), CutoffHz(distance, s, minCutoffHz), pitch);
    }

    /// <summary>How one cue is played: stereo pan, volume, low-pass cutoff, pitch.</summary>
    public readonly struct CueMix
    {
        /// <summary>Stereo pan, -1 (left) to 1 (right). AudioSource.panStereo.</summary>
        public readonly float Pan;
        /// <summary>Volume in dB (0 = clip level).</summary>
        public readonly float VolumeDb;
        /// <summary>Low-pass cutoff (Hz). &gt;= 22000 means unfiltered.</summary>
        public readonly float LowpassHz;
        /// <summary>Pitch multiplier.</summary>
        public readonly float Pitch;

        /// <summary>Creates a mix.</summary>
        public CueMix(float pan, float volumeDb = 0f, float lowpassHz = 22000f, float pitch = 1f)
        {
            Pan = pan;
            VolumeDb = volumeDb;
            LowpassHz = lowpassHz;
            Pitch = pitch;
        }

        /// <summary>Centred, 0 dB, unfiltered, normal pitch (player sounds, GDD 3.3 / 3.4).</summary>
        public static CueMix Center => new CueMix(0f);
    }
}
