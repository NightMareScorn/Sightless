using System;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the level prefabs of DEV-14: Prefabs/World/Hazard_Spikes.prefab (a <see cref="SpikeStrip"/> with its
    /// <see cref="HazardZone"/> child and its tiled sprite child, placeholder tile_spikes_ph until ART-08). Rebuilt every time;
    /// never edit the prefab by hand. Menu: Sightless → Build World Prefabs.
    /// </summary>
    public static class WorldPrefabBuilder
    {
        /// <summary>The spikes prefab.</summary>
        internal const string SPIKES_PREFAB_PATH = "Assets/_Project/Prefabs/World/Hazard_Spikes.prefab";
        /// <summary>The placeholder spike tile (32 × 32).</summary>
        internal const string SPIKES_TILE_PATH = "Assets/_Project/Art/Tiles/_placeholder/tile_spikes_ph.png";
        /// <summary>Tiles of the prefab as saved (each instance sets its own).</summary>
        private const int DEFAULT_TILES = 4;

        [MenuItem("Sightless/Build World Prefabs")]
        public static void Build() => BuildSpikes();

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.WorldPrefabBuilder.BuildFromCommandLine</c>.</summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Builds (or rebuilds) the spikes prefab and returns it.</summary>
        public static GameObject BuildSpikes()
        {
            var tile = AssetDatabase.LoadAssetAtPath<Sprite>(SPIKES_TILE_PATH);
            if (tile == null) throw new InvalidOperationException($"Missing {SPIKES_TILE_PATH}");
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(B.UNLIT_MATERIAL_PATH);

            var root = new GameObject("Hazard_Spikes");
            try
            {
                var zoneGo = new GameObject("Zone (Spikes)");
                zoneGo.transform.SetParent(root.transform, false);
                var zone = zoneGo.AddComponent<HazardZone>();

                var spriteGo = new GameObject("Spikes (tiled)");
                spriteGo.transform.SetParent(root.transform, false);
                var renderer = spriteGo.AddComponent<SpriteRenderer>();
                renderer.sprite = tile;
                if (unlit != null) renderer.sharedMaterial = unlit;
                renderer.sortingOrder = 1;

                var strip = root.AddComponent<SpikeStrip>();
                strip.SetParts(zone, renderer);
                strip.SetTiles(DEFAULT_TILES);

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SPIKES_PREFAB_PATH));
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SPIKES_PREFAB_PATH);
                Debug.Log($"[WorldPrefabBuilder] built {SPIKES_PREFAB_PATH}");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// An instance of the spikes prefab under <paramref name="parent"/>, its bottom centre at <paramref name="bottomCentre"/>,
        /// <paramref name="tiles"/> long. How LD-02 places one per run of '^' in area1_map.txt.
        /// </summary>
        public static SpikeStrip PlaceSpikes(Transform parent, Vector2 bottomCentre, int tiles)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SPIKES_PREFAB_PATH);
            if (prefab == null) prefab = BuildSpikes();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = bottomCentre;
            var strip = go.GetComponent<SpikeStrip>();
            strip.SetTiles(tiles);
            PrefabUtility.RecordPrefabInstancePropertyModifications(strip);
            foreach (Transform child in go.transform) PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            PrefabUtility.RecordPrefabInstancePropertyModifications(strip.Zone);
            PrefabUtility.RecordPrefabInstancePropertyModifications(strip.Sprite);
            return strip;
        }
    }
}
