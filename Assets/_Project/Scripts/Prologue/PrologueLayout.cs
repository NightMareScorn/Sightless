using System;
using UnityEngine;

namespace Sightless.Prologue
{
    /// <summary>
    /// Where things are in the Prologue (LD-01 spec B and the map decided 11/12/2026), in world units: x of a column's left
    /// edge = column, feet y of a row = row + 1. The defaults match <c>prologue_map.txt</c>; the director reads the scene's
    /// layout markers over them, so the scene can be edited by hand without touching code.
    /// </summary>
    [Serializable]
    public struct PrologueLayout
    {
        [Tooltip("Beat 1 ends when the feet pass this x (the left edge of arena A).")]
        public float yardEndX;
        [Tooltip("An arena locks when the feet are this far inside its left edge (spec D: 2 u).")]
        public float lockInset;
        [Tooltip("Left and right edges (x) of arena A, C, D and the hall.")]
        public Vector2 arenaA, arenaC, arenaD, hall;
        [Tooltip("Beat 6's bandits appear when the feet pass this x (124).")]
        public float banditsX;
        [Tooltip("The beam scene of beat 7 starts when the feet pass this x (146).")]
        public float beamX;
        [Tooltip("Beat 8 starts when the feet pass this x (162).")]
        public float gateX;
        [Tooltip("Where the Saber Bandit appears and starts running left into arena A (beat 2).")]
        public float saberEntryX;
        [Tooltip("Where the Spearman appears and starts running left into arena A (beat 4).")]
        public float spearmanEntryX;
        [Tooltip("When the Disciple is right of this as the Spearman (beat 4) is due, it walks to centreX first.")]
        public float spearmanRoomX;
        [Tooltip("When the Disciple is right of this as the Saber (beat 2) is due, it walks to centreX first.")]
        public float saberRoomX;
        [Tooltip("Where the Disciple walks to (controls locked) to leave room for an enemy running in.")]
        public float arenaACentreX;
        [Tooltip("The Spearman never stops right of this: at least 5 u behind it to the right wall (Perfect Dodge pull ≤ 4 u).")]
        public float spearmanMaxStopX;
        [Tooltip("Beat 7: the Elder walks ahead to this x (the gap between the two beams).")]
        public float elderLeadX;
        [Tooltip("Beat 7: the Disciple walks to this x and stops.")]
        public float discipleStopX;
        [Tooltip("P1-03 plays when the feet stand on roof A (feet y) within this x range (the last 3 u before the gap).")]
        public Vector2 roofAEdgeRange;
        [Tooltip("Feet y when standing on roof A.")]
        public float roofAFeetY;
        [Tooltip("Feet y on the ground.")]
        public float groundFeetY;
        [Tooltip("Camera centre y while held on an arena (the bottom of the view shows two ground rows).")]
        public float holdFocusY;
        [Tooltip("Respawn x of beats 1…8 (feet on the ground).")]
        public float[] respawnX;
        [Tooltip("Where the Elder is put after a respawn or a debug jump, beats 1…8.")]
        public float[] elderRespawnX;
        [Tooltip("Where the Elder stands in beat 6 to hold the right bandit (129).")]
        public float elderBlockX;
        [Tooltip("Where the Elder stands in beat 8, between the Disciple and the Sect Leader.")]
        public float elderGateX;

        /// <summary>The layout of the map decided on 11/12/2026, arena B removed after play test 1.</summary>
        public static PrologueLayout Default => new PrologueLayout
        {
            yardEndX = 58f,
            lockInset = 2f,
            arenaA = new Vector2(58f, 78f),
            arenaC = new Vector2(86f, 106f),
            arenaD = new Vector2(116f, 136f),
            hall = new Vector2(136f, 154f),
            banditsX = 124f,
            beamX = 146f,
            gateX = 162f,
            saberEntryX = 76.5f,
            spearmanEntryX = 76.5f,
            saberRoomX = 75f,
            spearmanRoomX = 70.5f,
            arenaACentreX = 68f,
            spearmanMaxStopX = 73f,
            elderLeadX = 147f,
            discipleStopX = 144f,
            roofAEdgeRange = new Vector2(28f, 31f),
            roofAFeetY = 6f,
            groundFeetY = 1f,
            holdFocusY = 4.625f,
            respawnX = new[] { 2f, 61f, 61f, 61f, 89f, 125f, 139f, 162f },
            elderRespawnX = new[] { 4f, 59f, 59f, 59f, 87f, 129f, 137f, 160f },
            elderBlockX = 129f,
            elderGateX = 165f,
        };

        /// <summary>Left and right edges of <paramref name="arena"/>.</summary>
        public Vector2 Edges(PrologueArena arena)
        {
            switch (arena)
            {
                case PrologueArena.A: return arenaA;
                case PrologueArena.C: return arenaC;
                case PrologueArena.D: return arenaD;
                default: return hall;
            }
        }

        /// <summary>The feet x past which <paramref name="arena"/> locks (left edge + inset).</summary>
        public float LockX(PrologueArena arena) => Edges(arena).x + lockInset;

        /// <summary>Where the Elder waits during a fight in <paramref name="arena"/>: near its left wall, not in the middle.</summary>
        public float ElderWaitX(PrologueArena arena) => Edges(arena).x + 1f;

        /// <summary>The held camera centre of <paramref name="arena"/>.</summary>
        public Vector2 CameraFocus(PrologueArena arena)
        {
            Vector2 e = Edges(arena);
            return new Vector2((e.x + e.y) * 0.5f, holdFocusY);
        }

        /// <summary>The respawn point of <paramref name="beat"/> (1…8), feet on the ground.</summary>
        public Vector2 RespawnPoint(int beat) => new Vector2(At(respawnX, beat), groundFeetY);

        /// <summary>Where the Elder is put after a respawn or jump to <paramref name="beat"/>.</summary>
        public float ElderRespawnX(int beat) => At(elderRespawnX, beat);

        private static float At(float[] values, int beat)
        {
            if (values == null || values.Length == 0) return 0f;
            return values[Mathf.Clamp(beat, 1, values.Length) - 1];
        }
    }
}
