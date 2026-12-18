using System;
using System.Linq;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// ART-14: adds the Strike slash picture to the Player prefab (a "Slash" child SpriteRenderer above the Disciple and a
    /// <see cref="StrikeSlashVisual"/> with the four sheets). Safe to run again: it reuses what is there.
    /// Menu: Sightless → Add Strike Slash To Player.
    /// </summary>
    public static class StrikeSlashSetup
    {
        private const string PREFAB = "Assets/_Project/Prefabs/Player.prefab";
        private const string VFX_DIR = "Assets/_Project/Art/VFX/Combat";

        /// <summary>Adds or updates the slash on the Player prefab.</summary>
        [MenuItem("Sightless/Add Strike Slash To Player")]
        public static void Apply()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PREFAB);
            try
            {
                SpriteRenderer body = root.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "Sprite")
                                      ?? root.GetComponentInChildren<SpriteRenderer>(true);
                Transform child = root.transform.Find("Slash");
                if (child == null)
                {
                    var go = new GameObject("Slash");
                    go.transform.SetParent(root.transform, false);
                    child = go.transform;
                }

                SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();
                if (body != null)
                {
                    sr.sharedMaterial = body.sharedMaterial;
                    sr.sortingLayerID = body.sortingLayerID;
                    sr.sortingOrder = body.sortingOrder + 1;
                }
                sr.enabled = false;

                var visual = root.GetComponent<StrikeSlashVisual>();
                if (visual == null) visual = root.AddComponent<StrikeSlashVisual>();
                var so = new SerializedObject(visual);
                so.FindProperty("slash").objectReferenceValue = sr;
                SetSheet(so, "strike1", "vfx_slash_strike1");
                SetSheet(so, "strike2", "vfx_slash_strike2");
                SetSheet(so, "strike3", "vfx_slash_strike3");
                SetSheet(so, "counter", "vfx_slash_counter");
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PREFAB);
                Debug.Log($"[StrikeSlashSetup] slash added to {PREFAB}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.StrikeSlashSetup.ApplyFromCommandLine</c>.</summary>
        public static void ApplyFromCommandLine()
        {
            try
            {
                Apply();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void SetSheet(SerializedObject so, string field, string sheet)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath($"{VFX_DIR}/{sheet}.png").OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            if (sprites.Length != StrikeSlashTiming.FRAMES)
                throw new InvalidOperationException($"{sheet}: {sprites.Length} sprites, expected {StrikeSlashTiming.FRAMES}.");
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
