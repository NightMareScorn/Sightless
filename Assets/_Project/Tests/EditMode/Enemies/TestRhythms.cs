using Sightless.Enemies;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// Builds <see cref="EnemyRhythm"/> instances for tests that need a known number of hits per combo (DEV-28: the real
    /// rhythms draw it at random). Destroy the result in TearDown.
    /// </summary>
    public static class TestRhythms
    {
        /// <summary>
        /// A rhythm that plays <paramref name="pattern"/> over and over (e.g. {2} = always two hits), the other values copied
        /// from <paramref name="template"/> (or the defaults) and the hits <paramref name="gap"/> s apart.
        /// </summary>
        public static EnemyRhythm Pattern(EnemyRhythm template, float gap, params int[] pattern)
        {
            var rhythm = ScriptableObject.CreateInstance<EnemyRhythm>();
            var so = new SerializedObject(rhythm);
            if (template != null)
            {
                so.FindProperty("firstActiveDelaySeconds").floatValue = template.FirstActiveDelaySeconds;
                so.FindProperty("comboIntervalSeconds").floatValue = template.ComboIntervalSeconds;
                so.FindProperty("scheduleAheadSeconds").floatValue = template.ScheduleAheadSeconds;
            }
            so.FindProperty("hitGapSeconds").floatValue = gap;
            SerializedProperty p = so.FindProperty("hitPattern");
            p.arraySize = pattern.Length;
            for (int i = 0; i < pattern.Length; i++) p.GetArrayElementAtIndex(i).intValue = pattern[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return rhythm;
        }
    }
}
