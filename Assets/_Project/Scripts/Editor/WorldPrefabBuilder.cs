using System;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the level prefabs: Prefabs/World/Hazard_Spikes.prefab (a <see cref="SpikeStrip"/> with its
    /// <see cref="HazardZone"/> child and its tiled sprite child, tile_spikes) and
    /// Prefabs/World/Background_Area1.prefab (ART-08: a <see cref="ParallaxBackground"/> with two layers). Rebuilt every time;
    /// never edit the prefabs by hand. Menu: Sightless → Build World Prefabs.
    /// </summary>
    public static class WorldPrefabBuilder
    {
        /// <summary>The spikes prefab.</summary>
        internal const string SPIKES_PREFAB_PATH = "Assets/_Project/Prefabs/World/Hazard_Spikes.prefab";
        /// <summary>The spike tile (32 × 32).</summary>
        internal const string SPIKES_TILE_PATH = "Assets/_Project/Art/Tiles/Area1/tile_spikes.png";
        /// <summary>Tiles of the prefab as saved (each instance sets its own).</summary>
        private const int DEFAULT_TILES = 4;

        /// <summary>The Area 1 background.</summary>
        internal const string BACKGROUND_PREFAB_PATH = "Assets/_Project/Prefabs/World/Background_Area1.prefab";
        /// <summary>The far layer: sky, moon, clouds, mountains.</summary>
        internal const string BACKGROUND_FAR_PATH = "Assets/_Project/Art/Backgrounds/Area1/bg_area1_far.png";
        /// <summary>The mid layer: the burnt sect courtyard.</summary>
        internal const string BACKGROUND_MID_PATH = "Assets/_Project/Art/Backgrounds/Area1/bg_area1_mid.png";
        private const string WHITE_BLOCK_PATH = "Assets/_Project/Art/Placeholders/ph_block_white.png";
        /// <summary>Night, the bottom row of both images.</summary>
        internal static readonly Color NIGHT = new Color32(0x1b, 0x1a, 0x26, 0xff);

        // All behind the level (tiles start at 0); Underground hides both layers below the ground.
        internal const int FAR_FILL_SORTING = -101, FAR_SORTING = -100, MID_FILL_SORTING = -91, MID_SORTING = -90;
        internal const int UNDERGROUND_SORTING = -80;
        private static readonly Vector2 FAR_SCROLL = new Vector2(0.9f, 0.95f), MID_SCROLL = new Vector2(0.65f, 0.85f);
        // From the approved mockup, above the main floor: the foot of the courtyard walls is 0.625 u below the floor.
        private const float FAR_BASE_Y = -1.3125f, MID_BASE_Y = -2.3125f;
        private const float REFERENCE_Y = 4.625f;  // camera height over the floor, at rest in a room ending 1 u below it
        private const float DEFAULT_GROUND_Y = -1f; // the underside of a floor 1 u thick
        private const float VIEW_WIDTH = 20f;
        private const float FILL_HEIGHT = 40f;
        private static readonly Vector2 UNDERGROUND_SIZE = new Vector2(1000f, 100f); // wider than any area

        [MenuItem("Sightless/Build World Prefabs")]
        public static void Build()
        {
            BuildSpikes();
            BuildBackground();
        }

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

        /// <summary>Builds (or rebuilds) the Area 1 background prefab and returns it.</summary>
        public static GameObject BuildBackground()
        {
            Sprite far = Need<Sprite>(BACKGROUND_FAR_PATH), mid = Need<Sprite>(BACKGROUND_MID_PATH);
            var white = Need<Sprite>(WHITE_BLOCK_PATH);
            var unlit = Need<Material>(B.UNLIT_MATERIAL_PATH);

            var root = new GameObject("Background_Area1");
            try
            {
                ParallaxLayer farLayer = Layer(root.transform, "Far (sky, mountains)", far, white, unlit, FAR_SCROLL, FAR_BASE_Y,
                    FAR_SORTING, FAR_FILL_SORTING);
                ParallaxLayer midLayer = Layer(root.transform, "Mid (burnt courtyard)", mid, white, unlit, MID_SCROLL, MID_BASE_Y,
                    MID_SORTING, MID_FILL_SORTING);
                SpriteRenderer underground = B.Box(root.transform, "Underground", Vector2.zero, UNDERGROUND_SIZE, white, unlit,
                    UNDERGROUND_SORTING);
                underground.color = NIGHT;

                var background = root.AddComponent<ParallaxBackground>();
                background.SetParts(underground, farLayer, midLayer);
                background.SetGroundY(DEFAULT_GROUND_Y);
                background.Apply(new Vector2(0f, REFERENCE_Y)); // how it looks in the editor, before the camera moves it

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(BACKGROUND_PREFAB_PATH));
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BACKGROUND_PREFAB_PATH);
                Debug.Log($"[WorldPrefabBuilder] built {BACKGROUND_PREFAB_PATH}");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>A layer: its image repeated across the view, and a Night block from the image's bottom downwards.</summary>
        private static ParallaxLayer Layer(Transform root, string name, Sprite sprite, Sprite white, Material unlit,
            Vector2 scroll, float baseY, int order, int fillOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var image = go.AddComponent<SpriteRenderer>();
            image.sprite = sprite;
            image.sharedMaterial = unlit;
            image.sortingOrder = order;
            image.drawMode = SpriteDrawMode.Tiled;
            float width = ParallaxMath.TiledWidth(VIEW_WIDTH, sprite.bounds.size.x);
            image.size = new Vector2(width, sprite.bounds.size.y);

            // Named after its layer: names must be unique for a rebuilt prefab to keep its file ids.
            SpriteRenderer fill = B.Box(go.transform, $"Fill under {name}", new Vector2(0f, -FILL_HEIGHT * 0.5f),
                new Vector2(width, FILL_HEIGHT), white, unlit, fillOrder);
            fill.color = NIGHT;

            var layer = go.AddComponent<ParallaxLayer>();
            layer.Configure(image, scroll, baseY, REFERENCE_Y);
            return layer;
        }

        /// <summary>
        /// An instance of the Area 1 background: <paramref name="floor"/> is on the top of the area's main floor,
        /// <paramref name="groundY"/> the top of the Underground block above it. One per scene.
        /// </summary>
        public static ParallaxBackground PlaceBackground(Vector2 floor, float groundY)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BACKGROUND_PREFAB_PATH);
            if (prefab == null) prefab = BuildBackground();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = floor;
            var background = go.GetComponent<ParallaxBackground>();
            background.SetGroundY(groundY);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(background);
            PrefabUtility.RecordPrefabInstancePropertyModifications(background.Underground.transform);
            return background;
        }

        /// <summary>
        /// A still block over <paramref name="area"/> that hides the sky in a room under the ground: colour and sorting of the
        /// Underground block.
        /// </summary>
        public static SpriteRenderer PlaceNight(Transform parent, string name, Rect area)
        {
            SpriteRenderer night = B.Box(parent, name, area.center, area.size, Need<Sprite>(WHITE_BLOCK_PATH),
                Need<Material>(B.UNLIT_MATERIAL_PATH), UNDERGROUND_SORTING);
            night.color = NIGHT;
            return night;
        }

        private static T Need<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException($"Missing {path}");
            return asset;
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
