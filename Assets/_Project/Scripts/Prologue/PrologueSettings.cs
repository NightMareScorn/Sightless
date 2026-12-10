using System;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>The Prologue's tuning (LD-01 spec E, F and the answers of 11/12/2026). Defaults are the spec's numbers.</summary>
    [Serializable]
    public struct PrologueSettings
    {
        [Header("Combat")]
        [Tooltip("Tell 1 → T of every Prologue enemy (s). Spec E: 1.5.")]
        [Min(0.1f)] public float leadTimeSeconds;
        [Tooltip("The Tell 1 preview is scheduled this far ahead of the arena lock (s).")]
        [Min(0.05f)] public float previewAheadSeconds;
        [Tooltip("The TEACH lines start this long after the preview Tell 1 starts sounding (s). Q3: 0.4.")]
        [Min(0f)] public float previewToTeachSeconds;
        [Tooltip("After the TEACH lines end, new combos stay held this long (s). Q3: 0.5.")]
        [Min(0f)] public float teachToFightSeconds;
        [Tooltip("P7-03 plays the first time health is at or under this fraction in beats 2–6 without a drink. 0.4.")]
        [Range(0f, 1f)] public float lowHealthFraction;
        [Tooltip("Pushing into a locked arena's wall: the Elder's P0-02 at most this often, s (LD-01 fix 1 B).")]
        [Min(0f)] public float wallNagIntervalSeconds;

        [Header("Arena A entrances (beats 2, 4)")]
        [Tooltip("Running speed of the Saber and the Spearman coming into arena A (u/s). Fix 1 A: ~6.")]
        [Min(0.5f)] public float entrySpeed;
        [Tooltip("They stop at their attack reach minus this from the Disciple (u). Fix 1 A: 0.5 (Saber 1.5, Spearman 2.5).")]
        [Min(0f)] public float entryStopMargin;
        [Tooltip("Speed of the Disciple walking by itself (to the arena centre; beat 7) (u/s). Q-F2: ~3.")]
        [Min(0.5f)] public float discipleWalkSpeed;

        [Header("Beat 7 (fix 1 D: the Disciple pushes the Elder out from under the beam)")]
        [Tooltip("The Elder walks ahead to the gap between the beams at this speed (u/s). Q-F10: 3.")]
        [Min(0.5f)] public float elderLeadSpeed;
        [Tooltip("The crack (t0) comes this long after P7-01 is typed out (s). Fix 1 D: 0.4.")]
        [Min(0f)] public float crackAfterTypedSeconds;
        [Tooltip("…and not before the Elder has stood at its spot and turned this long (s). Q-F10: 0.2.")]
        [Min(0f)] public float elderTurnSeconds;
        [Tooltip("Dust and embers fall this long after the crack (s). Fix 1 D: 0.3.")]
        [Min(0f)] public float dustAfterCrackSeconds;
        [Tooltip("The Disciple's push starts this long after the crack (s). Fix 1 D: 0.3.")]
        [Min(0f)] public float pushStartSeconds;
        [Tooltip("…and reaches the Elder's spot (the Elder is pushed) this long after the crack (s). Fix 1 D: 0.7.")]
        [Min(0f)] public float pushEndSeconds;
        [Tooltip("The Elder is pushed this far to the right (u). Fix 1 D: 2.5.")]
        [Min(0f)] public float elderPushDistance;
        [Tooltip("The beam hits the Disciple this long after the crack (s). Fix 1 D: 1.0.")]
        [Min(0f)] public float beamHitSeconds;
        [Tooltip("The beam block falls from the top of the frame during this long before the hit (s). Q-F11: 0.2.")]
        [Min(0f)] public float beamFallSeconds;
        [Tooltip("The Disciple kneels this long after the hit; the controls come back when it stands (s). Fix 1 D: 0.8.")]
        [Min(0f)] public float kneelSeconds;
        [Tooltip("Health after the beam. Spec E: 30.")]
        [Min(1)] public int beamHealth;
        [Tooltip("Tea charges at the start of beat 7 (and after a respawn). Spec E, F: 2.")]
        [Min(0)] public int teaCharges;

        [Header("Elder")]
        [Tooltip("Distance behind the Disciple when following (u). Spec C: 2.")]
        [Min(0f)] public float elderFollowDistance;
        [Tooltip("The Elder appears behind the Disciple when farther than this (u). Spec C: 12.")]
        [Min(1f)] public float elderTeleportDistance;
        [Tooltip("Walking speed of the Elder (u/s).")]
        [Min(0.5f)] public float elderWalkSpeed;
        [Tooltip("Running speed of the Elder (beat 6 to the right bandit) (u/s).")]
        [Min(0.5f)] public float elderRunSpeed;
        [Tooltip("Push back when the right bandit gets past (u). Spec E: 1.5.")]
        [Min(0f)] public float elderPushBack;

        [Header("Camera")]
        [Tooltip("Follow ↔ held blend (s). Spec D: 0.35.")]
        [Min(0f)] public float cameraBlendSeconds;

        [Header("Beat 8")]
        [Tooltip("P8-02 ends → the cut (s).")]
        [Min(0f)] public float slashDelaySeconds;
        [Tooltip("The cut → P8-03 (the Elder has fallen) (s).")]
        [Min(0f)] public float elderFallToLineSeconds;
        [Tooltip("P8-03 ends → the Disciple falls and the screen fades to black over this (s).")]
        [Min(0f)] public float fadeSeconds;
        [Tooltip("Black → P8-04 (s).")]
        [Min(0f)] public float blackToTextSeconds;

        /// <summary>The spec's values.</summary>
        public static PrologueSettings Default => new PrologueSettings
        {
            leadTimeSeconds = 1.5f,
            previewAheadSeconds = 0.3f,
            previewToTeachSeconds = 0.4f,
            teachToFightSeconds = 0.5f,
            lowHealthFraction = 0.4f,
            wallNagIntervalSeconds = 6f,
            entrySpeed = 6f,
            entryStopMargin = 0.5f,
            discipleWalkSpeed = 3f,
            elderLeadSpeed = 3f,
            crackAfterTypedSeconds = 0.4f,
            elderTurnSeconds = 0.2f,
            dustAfterCrackSeconds = 0.3f,
            pushStartSeconds = 0.3f,
            pushEndSeconds = 0.7f,
            elderPushDistance = 2.5f,
            beamHitSeconds = 1.0f,
            beamFallSeconds = 0.2f,
            kneelSeconds = 0.8f,
            beamHealth = 30,
            teaCharges = 2,
            elderFollowDistance = 2f,
            elderTeleportDistance = 12f,
            elderWalkSpeed = 6f,
            elderRunSpeed = 9f,
            elderPushBack = 1.5f,
            cameraBlendSeconds = 0.35f,
            slashDelaySeconds = 0.6f,
            elderFallToLineSeconds = 1.0f,
            fadeSeconds = 2.0f,
            blackToTextSeconds = 0.5f,
        };
    }
}
