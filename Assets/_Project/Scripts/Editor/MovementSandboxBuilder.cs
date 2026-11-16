using System;
using System.IO;
using Sightless.CameraRig;
using Sightless.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the DEV-02/DEV-03 movement test rooms: the PlayerMovementConfig asset, a greybox
    /// block sprite, the Player prefab and the scene Sandbox/MovementSandbox. The DEV-03 room
    /// (x 49-94) has a 4 u pit, a 5 u step, a stack of one-way platforms, a tower for a
    /// hard landing (10 u drop) and a roll-through enemy dummy. Keys 1/2 warp to the two rooms
    /// (SandboxWarpKeys). The camera follows GDD 2.10 (GD-07): one camera per room, look-ahead,
    /// screen shake on H/G/C. The configs
    /// and prefab are created only when missing (so tuned values survive); the scene is
    /// rebuilt every time. Menu: Sightless → Build Movement Sandbox.
    /// </summary>
    public static class MovementSandboxBuilder
    {
        private const string CONFIG_PATH = "Assets/_Project/Data/Config/PlayerMovementConfig.asset";
        private const string CAMERA_CONFIG_PATH = "Assets/_Project/Data/Config/CameraConfig.asset";
        private const string BLOCK_TEXTURE_PATH = "Assets/_Project/Art/Tiles/tile_greybox.png";
        private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Player.prefab";
        private const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/MovementSandbox.unity";
        private const string DISCIPLE_SPRITE_PATH = "Assets/_Project/Art/Characters/Disciple/chr_disciple_idle.png";
        private const string UNLIT_MATERIAL_PATH = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const string SANDBOX_PLAYER_PATH = "Builds/Sandbox/Sightless.exe";

        private const int PPU = 32;
        private static readonly Color VOID = new Color32(0x0b, 0x0a, 0x12, 0xff);
        private static readonly Color INK_SLATE = new Color32(0x42, 0x45, 0x56, 0xff);
        private static readonly Color ASH = new Color32(0x6b, 0x64, 0x70, 0xff);
        private static readonly Color ONE_WAY_TINT = new Color32(0x9a, 0x8f, 0x7a, 0xff);
        private static readonly Color ENEMY_TINT = new Color32(0xa0, 0x4a, 0x3a, 0xff);
        private static readonly Vector2 ROOM2_SPAWN = new Vector2(50f, 0.01f);
        private static readonly Vector2 PLAYER_SIZE = new Vector2(0.6f, 1.6f);
        private static readonly Vector2 SPAWN = new Vector2(3f, 0.01f);

        /// <summary>Creates any missing assets and rebuilds the sandbox scene.</summary>
        [MenuItem("Sightless/Build Movement Sandbox")]
        public static void Build()
        {
            PlayerMovementConfig config = GetOrCreateConfig();
            Sprite block = GetOrCreateBlockSprite();
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UNLIT_MATERIAL_PATH);
            if (unlit == null) throw new InvalidOperationException($"Missing {UNLIT_MATERIAL_PATH}");
            GameObject prefab = GetOrCreatePlayerPrefab(config, unlit);
            CameraConfig cameraConfig = GetOrCreate<CameraConfig>(CAMERA_CONFIG_PATH);
            BuildScene(prefab, block, unlit, cameraConfig);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MovementSandboxBuilder] built {SCENE_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.MovementSandboxBuilder.BuildFromCommandLine</c>.</summary>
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

        /// <summary>Builds a Windows player containing only the sandbox scene, into the ignored Builds/ folder.</summary>
        [MenuItem("Sightless/Build Sandbox Player (Windows)")]
        public static void BuildSandboxPlayer()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { SCENE_PATH },
                locationPathName = SANDBOX_PLAYER_PATH,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[MovementSandboxBuilder] sandbox player build: {report.summary.result}");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static PlayerMovementConfig GetOrCreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<PlayerMovementConfig>(CONFIG_PATH);
            if (config != null) return config;

            EnsureFolder("Assets/_Project/Data", "Config");
            config = ScriptableObject.CreateInstance<PlayerMovementConfig>();
            AssetDatabase.CreateAsset(config, CONFIG_PATH);
            return config;
        }

        private static Sprite GetOrCreateBlockSprite()
        {
            if (!File.Exists(BLOCK_TEXTURE_PATH))
            {
                var tex = new Texture2D(PPU, PPU, TextureFormat.RGBA32, false);
                var pixels = new Color[PPU * PPU];
                for (int y = 0; y < PPU; y++)
                for (int x = 0; x < PPU; x++)
                    pixels[y * PPU + x] = y == PPU - 1 || x == 0 ? ASH : INK_SLATE; // top-left edge lit
                tex.SetPixels(pixels);
                File.WriteAllBytes(BLOCK_TEXTURE_PATH, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(BLOCK_TEXTURE_PATH);

                var importer = (TextureImporter)AssetImporter.GetAtPath(BLOCK_TEXTURE_PATH);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PPU;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(BLOCK_TEXTURE_PATH);
        }

        private static GameObject GetOrCreatePlayerPrefab(PlayerMovementConfig config, Material unlit)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PREFAB_PATH);
            if (existing != null) return existing;

            var root = new GameObject("Player");
            try
            {
                var body = root.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;

                var box = root.AddComponent<BoxCollider2D>();
                box.size = PLAYER_SIZE;
                box.offset = new Vector2(0f, PLAYER_SIZE.y * 0.5f);

                var motor = root.AddComponent<PlayerMotor>();
                SetReference(motor, "config", config);
                root.AddComponent<MotorDebugInput>();

                var spriteGo = new GameObject("Sprite");
                spriteGo.transform.SetParent(root.transform, false);
                var sr = spriteGo.AddComponent<SpriteRenderer>();
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DISCIPLE_SPRITE_PATH);
                sr.sharedMaterial = unlit;
                sr.sortingOrder = 10;

                var facing = root.AddComponent<PlayerFacingSprite>();
                SetReference(facing, "motor", motor);
                SetReference(facing, "spriteRenderer", sr);

                return PrefabUtility.SaveAsPrefabAsset(root, PLAYER_PREFAB_PATH);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildScene(GameObject playerPrefab, Sprite block, Material unlit, CameraConfig cameraConfig)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = SPAWN;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(SPAWN.x, SPAWN.y, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = VOID;
            var ppc = camGo.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = PPU;
            ppc.refResolutionX = 640;
            ppc.refResolutionY = 360;
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

            BuildCameraRig(player, cameraConfig);

            var level = new GameObject("Level").transform;
            // Floor top is y = 0. Rects are (xMin, yMin, xMax, yMax) in units.
            Block(level, "Floor A", -1, -4, 30, 0, block, unlit);
            Block(level, "Floor B", 34, -4, 49, 0, block, unlit);
            Block(level, "Pit 4u wide 3u deep", 30, -4, 34, -3, block, unlit);
            Block(level, "Wall L", -2, -4, -1, 16, block, unlit);
            Block(level, "Ceiling", -2, 15, 95, 16, block, unlit);
            Block(level, "Step 3u (single jump)", 8, 0, 10, 3, block, unlit);
            Block(level, "Ledge 5u (double jump)", 14, 0, 16, 5, block, unlit);
            Block(level, "Overhang (corner correction)", 20, 3.3f, 23, 4, block, unlit);
            Block(level, "Platform 2.5u", 25, 2.5f, 28, 3, block, unlit);
            Block(level, "Platform 2u (ledge pop)", 38, 0, 41, 2, block, unlit);

            // DEV-03 room: pit 4 u wide (5 u deep, climb out with double jump + ledge grab),
            // step 5 u high, one-way platforms 2.5 u apart, tower top 10 u (hard landing).
            var room2 = new GameObject("DEV-03 Room").transform;
            room2.SetParent(level, false);
            Block(room2, "Floor C", 49, -6, 60, 0, block, unlit);
            Block(room2, "Pit 4u wide 5u deep (bottom)", 60, -6, 64, -5, block, unlit);
            Block(room2, "Floor D", 64, -6, 72, 0, block, unlit);
            Block(room2, "Step 5u", 72, -6, 78, 5, block, unlit);
            Block(room2, "Floor E", 78, -6, 94, 0, block, unlit);
            OneWay(room2, "One-way 2.5u", 81, 2.25f, 84, 2.5f, block, unlit);
            OneWay(room2, "One-way 5u", 84, 4.75f, 87, 5f, block, unlit);
            OneWay(room2, "One-way 7.5u", 81, 7.25f, 84, 7.5f, block, unlit);
            Block(room2, "Tower 10u (drop right: hard landing)", 87, 0, 89, 10, block, unlit);
            Block(room2, "Wall R", 94, -6, 95, 16, block, unlit);
            EnemyDummy(room2, "Enemy dummy (roll through)", 55f, block, unlit);

            var warps = new GameObject("Warp Points").transform;
            Transform warp1 = Marker(warps, "1 DEV-02 room", SPAWN);
            Transform warp2 = Marker(warps, "2 DEV-03 room", ROOM2_SPAWN);
            // Warp keys live on the scene, not the prefab (the prefab's input is InputReader).
            var warpKeys = warps.gameObject.AddComponent<SandboxWarpKeys>();
            var so = new SerializedObject(warpKeys);
            so.FindProperty("motor").objectReferenceValue = player.GetComponent<PlayerMotor>();
            SerializedProperty list = so.FindProperty("warpPoints");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = warp1;
            list.GetArrayElementAtIndex(1).objectReferenceValue = warp2;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
        }

        /// <summary>
        /// GD-07 / GDD 2.10 camera: one Cinemachine camera per room, confined to the room, switched
        /// by CameraRoomTracker (brain blend = Cut), plus ScreenShaker and debug keys H/G/C.
        /// </summary>
        private static void BuildCameraRig(GameObject player, CameraConfig config)
        {
            // NewScene unloads unused assets, so the instance passed in may be gone: reload by path.
            if (config == null) config = AssetDatabase.LoadAssetAtPath<CameraConfig>(CAMERA_CONFIG_PATH);
            if (config == null) throw new InvalidOperationException($"Missing {CAMERA_CONFIG_PATH}");
            var motor = player.GetComponent<PlayerMotor>();
            var rig = new GameObject("Camera Rig");

            var shaker = rig.AddComponent<ScreenShaker>();
            SetReference(shaker, "config", config);
            SetReference(shaker, "player", motor);

            // Room bounds, (xMin, yMin, xMax, yMax) in units, walls and ceiling included.
            Rect[] bounds =
            {
                Rect.MinMaxRect(-2f, -4f, 49f, 16f), // DEV-02 room
                Rect.MinMaxRect(49f, -6f, 95f, 16f), // DEV-03 room
            };
            string[] names = { "DEV-02 room", "DEV-03 room" };

            var tracker = rig.AddComponent<CameraRoomTracker>();
            var trackerSo = new SerializedObject(tracker);
            trackerSo.FindProperty("player").objectReferenceValue = player.transform;
            SerializedProperty roomList = trackerSo.FindProperty("rooms");
            roomList.arraySize = bounds.Length;

            PlayerCameraFollow firstFollow = null;
            for (int i = 0; i < bounds.Length; i++)
            {
                var boundsGo = new GameObject($"Bounds {names[i]}") { layer = 2 }; // Ignore Raycast
                boundsGo.transform.SetParent(rig.transform, false);
                var box = boundsGo.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.offset = bounds[i].center;
                box.size = bounds[i].size;

                var vcamGo = new GameObject($"CM {names[i]}");
                vcamGo.transform.SetParent(rig.transform, false);
                var vcam = vcamGo.AddComponent<CinemachineCamera>();
                vcam.Follow = player.transform;
                vcam.Priority = 0;
                LensSettings lens = vcam.Lens;
                lens.OrthographicSize = config.ViewHeight * 0.5f;
                vcam.Lens = lens;
                vcamGo.AddComponent<CinemachinePositionComposer>();
                vcamGo.AddComponent<CinemachinePixelPerfect>();
                var confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
                confiner.BoundingShape2D = box;
                var shake = vcamGo.AddComponent<CinemachineScreenShake>();
                SetReference(shake, "shaker", shaker);
                var follow = vcamGo.AddComponent<PlayerCameraFollow>();
                SetReference(follow, "config", config);
                SetReference(follow, "player", motor);
                if (firstFollow == null) firstFollow = follow;

                SerializedProperty room = roomList.GetArrayElementAtIndex(i);
                room.FindPropertyRelative("Bounds").objectReferenceValue = box;
                room.FindPropertyRelative("Camera").objectReferenceValue = vcam;
            }
            trackerSo.ApplyModifiedPropertiesWithoutUndo();

            var keys = rig.AddComponent<CameraDebugKeys>();
            SetReference(keys, "shaker", shaker);
            SetReference(keys, "follow", firstFollow);
            SetReference(keys, "rooms", tracker);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void Block(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
            Sprite sprite, Material unlit)
        {
            var size = new Vector2(xMax - xMin, yMax - yMin);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(xMin + size.x * 0.5f, yMin + size.y * 0.5f, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = unlit;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
        }

        /// <summary>A one-way platform: collider used by a PlatformEffector2D with Use One Way (read by Physics2DBoxCaster).</summary>
        private static void OneWay(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
            Sprite sprite, Material unlit)
        {
            Block(parent, name, xMin, yMin, xMax, yMax, sprite, unlit);
            GameObject go = parent.Find(name).gameObject;
            go.GetComponent<SpriteRenderer>().color = ONE_WAY_TINT;
            go.GetComponent<BoxCollider2D>().usedByEffector = true;
            var effector = go.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
        }

        /// <summary>A standing enemy-sized block that blocks walking but not rolling (RollThroughBody).</summary>
        private static void EnemyDummy(Transform parent, string name, float xCenter, Sprite sprite, Material unlit)
        {
            const float width = 0.8f;
            const float height = 1.6f;
            Block(parent, name, xCenter - width * 0.5f, 0f, xCenter + width * 0.5f, height, sprite, unlit);
            GameObject go = parent.Find(name).gameObject;
            go.GetComponent<SpriteRenderer>().color = ENEMY_TINT;
            go.AddComponent<RollThroughBody>();
        }

        private static Transform Marker(Transform parent, string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        private static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
