using System;
using System.Collections.Generic;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds Sandbox/AiSandbox (DEV-25 H): one long room, floor top at y 0, to try the enemy AI by playing. Left to right:
    /// <list type="bullet">
    /// <item><b>A</b> (x 0–30): Saber 1 patrols 18–34, but the floor ends at 30: it turns at the edge.</item>
    /// <item><b>Pit</b> (x 30–33, 3 u deep, a pit hazard with SafeGround on both sides): with the player across it, Saber 1
    /// waits at the edge.</item>
    /// <item><b>B</b> (x 33–62): a low wall at 44–45 (2.5 u, jump over it) hides Spearman 1, who patrols 48–58 under a
    /// one-way floor at y 5 (x 46–61, reached with a double jump): from up there it does not see the player.</item>
    /// <item>A tall wall at 62–63 (4 u) closes B. Above C, a ledge at x 64–67 (feet y 6) holds the Dart Thrower, who throws
    /// down onto C within 10 u in a straight line.</item>
    /// <item><b>C</b> (x 63–95): Saber 2 (patrol 68–78) and Spearman 2 (76–86) on one floor: they take turns and keep 1 u
    /// apart.</item>
    /// </list>
    /// Player, camera rig, combat director with attack turns, HUD, health keys (F5/F6/F7), the room reset when Tea runs
    /// out, and the AI readout (Editor only). Shared data assets are created only when missing. The scene is rebuilt
    /// every time; never edit it by hand. Menu: Sightless → Build AI Sandbox.
    /// </summary>
    public static class AiSandboxBuilder
    {
        private const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/AiSandbox.unity";
        /// <summary>Shared AI tuning (DEV-25), created on first build.</summary>
        internal const string AI_CONFIG_PATH = "Assets/_Project/Data/Enemies/EnemyAiConfig.asset";

        private static readonly Rect ROOM = Rect.MinMaxRect(-1f, -5f, 96f, 12f);
        private static readonly Vector2 SPAWN = new Vector2(4f, 0.01f);
        private const float FLOOR_BOTTOM = -5f;
        private const float PIT_MIN = 30f, PIT_MAX = 33f, PIT_FLOOR = -3f;
        private const float LOW_WALL_MIN = 44f, LOW_WALL_MAX = 45f, LOW_WALL_TOP = 2.5f;
        private const float UPPER_MIN = 46f, UPPER_MAX = 61f, UPPER_Y = 5f;
        private const float TALL_WALL_MIN = 62f, TALL_WALL_MAX = 63f, TALL_WALL_TOP = 4f;
        private const float LEDGE_MIN = 64f, LEDGE_MAX = 67f, LEDGE_Y = 6f;
        private static readonly float[] SAFE_GROUND_X = { 27f, 36f };

        /// <summary>One patrolling (or standing) enemy of the room.</summary>
        private readonly struct Placement
        {
            public readonly B.EnemyKit Kit;
            public readonly Vector2 Feet;
            public readonly float PatrolMin, PatrolMax;
            public readonly int Facing;
            public readonly bool Ai;

            public Placement(B.EnemyKit kit, Vector2 feet, float patrolMin, float patrolMax, int facing, bool ai)
            {
                Kit = kit;
                Feet = feet;
                PatrolMin = patrolMin;
                PatrolMax = patrolMax;
                Facing = facing;
                Ai = ai;
            }
        }

        /// <summary>Creates missing assets and rebuilds the scene.</summary>
        [MenuItem("Sightless/Build AI Sandbox")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var saberAttack = Need<AttackDefinition>(B.ATTACK_PATH);
            var saberRhythm = Need<EnemyRhythm>(B.RHYTHM_PATH);
            var saberProfile = Need<EnemyCombatProfile>(B.SABER_PROFILE_PATH);
            var spearAttack = Need<AttackDefinition>(B.SPEAR_ATTACK_PATH);
            var spearRhythm = Need<EnemyRhythm>(B.SPEAR_RHYTHM_PATH);
            var spearProfile = Need<EnemyCombatProfile>(B.SPEAR_PROFILE_PATH);
            var dartsAttack = Need<AttackDefinition>(B.DARTS_ATTACK_PATH);
            var dartsRhythm = Need<EnemyRhythm>(B.DARTS_RHYTHM_PATH);
            var dartsProfile = Need<EnemyCombatProfile>(B.DARTS_PROFILE_PATH);
            var judgement = Need<CombatJudgementConfig>(B.JUDGEMENT_PATH);
            var audio = Need<Sightless.Audio.CombatAudioConfig>(B.AUDIO_CONFIG_PATH);
            var strikeConfig = Need<StrikeConfig>(B.STRIKE_CONFIG_PATH);
            var vitals = new B.VitalsKit(Need<PlayerHealthConfig>(B.HEALTH_CONFIG_PATH),
                Need<Sightless.Audio.PlayerSoundsConfig>(B.PLAYER_SOUNDS_PATH),
                Need<Sightless.CameraRig.CameraConfig>(B.CAMERA_CONFIG_PATH));
            var unlit = Need<Material>(B.UNLIT_MATERIAL_PATH);
            var block = Need<Sprite>(B.BLOCK_TEXTURE_PATH);
            EnemyAiConfig aiConfig = B.GetOrCreate<EnemyAiConfig>(AI_CONFIG_PATH);

            B.BuildMainCamera(SPAWN);
            BuildLevel(block, unlit);

            B.CombatCore core = B.BuildCombatCore(scene, SPAWN, strikeConfig, judgement, audio, block, unlit,
                strikeDebugVisual: true);
            CombatDirector director = core.Director;

            Placement[] placements =
            {
                new Placement(Kit(typeof(SaberBandit), "Saber 1 (edge, pit)", saberAttack, saberRhythm, saberProfile),
                    new Vector2(22f, 0f), 18f, 34f, 1, true),
                new Placement(Kit(typeof(Spearman), "Spearman 1 (wall, floors)", spearAttack, spearRhythm, spearProfile),
                    new Vector2(53f, 0f), 48f, 58f, -1, true),
                new Placement(Kit(typeof(DartThrower), "Dart Thrower (ledge)", dartsAttack, dartsRhythm, dartsProfile),
                    new Vector2((LEDGE_MIN + LEDGE_MAX) * 0.5f, LEDGE_Y), 0f, 0f, 1, false),
                new Placement(Kit(typeof(SaberBandit), "Saber 2 (pair)", saberAttack, saberRhythm, saberProfile),
                    new Vector2(72f, 0f), 68f, 78f, 1, true),
                new Placement(Kit(typeof(Spearman), "Spearman 2 (pair)", spearAttack, spearRhythm, spearProfile),
                    new Vector2(82f, 0f), 76f, 86f, -1, true),
            };
            var enemies = new RhythmEnemy[placements.Length];
            var ais = new List<EnemyAi>();
            var parent = new GameObject("Enemies").transform;
            for (int i = 0; i < placements.Length; i++)
            {
                Placement p = placements[i];
                RhythmEnemy enemy = B.Enemy(p.Kit, director, block, unlit);
                enemy.transform.SetParent(parent, true);
                enemy.transform.position = new Vector3(p.Feet.x, p.Feet.y, 0f);
                enemies[i] = enemy;
                if (!p.Ai) continue;
                var ai = enemy.gameObject.AddComponent<EnemyAi>();
                B.SetRef(ai, "enemy", enemy);
                B.SetRef(ai, "config", aiConfig);
                var so = new SerializedObject(ai);
                so.FindProperty("patrolMinX").floatValue = p.PatrolMin;
                so.FindProperty("patrolMaxX").floatValue = p.PatrolMax;
                so.FindProperty("startFacing").intValue = p.Facing;
                so.ApplyModifiedPropertiesWithoutUndo();
                ais.Add(ai);
            }

            PlayerHealth health = BuildVitals(core, enemies, vitals, block, unlit);

            var readout = director.gameObject.AddComponent<AiDebugReadout>();
            B.SetRef(readout, "combat", director);
            B.SetRefs(readout, "enemies", ais.ToArray());
            if (health != null)
            {
                var keys = director.gameObject.AddComponent<HealthSandboxKeys>();
                B.SetRef(keys, "health", health);
            }

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AiSandboxBuilder] built {SCENE_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.AiSandboxBuilder.BuildFromCommandLine</c>.</summary>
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

        private static B.EnemyKit Kit(Type type, string name, AttackDefinition attack, EnemyRhythm rhythm,
            EnemyCombatProfile profile) => new B.EnemyKit(type, name, 0f, 0f, attack, rhythm, profile, true);

        private static void BuildLevel(Sprite block, Material unlit)
        {
            Transform level = new GameObject("Level").transform;
            B.Block(level, "Wall L", -1f, FLOOR_BOTTOM, 0f, ROOM.yMax, block, unlit);
            B.Block(level, "Floor A (edge at 30)", 0f, FLOOR_BOTTOM, PIT_MIN, 0f, block, unlit);
            B.Block(level, "Pit floor (3 u wide, 3 u deep)", PIT_MIN, FLOOR_BOTTOM, PIT_MAX, PIT_FLOOR, block, unlit);
            B.Block(level, "Floor B", PIT_MAX, FLOOR_BOTTOM, TALL_WALL_MIN, 0f, block, unlit);
            B.Block(level, "Low wall (hides Spearman 1)", LOW_WALL_MIN, 0f, LOW_WALL_MAX, LOW_WALL_TOP, block, unlit);
            OneWay(level, "Upper floor (one-way, y 5)", UPPER_MIN, UPPER_Y - 0.25f, UPPER_MAX, UPPER_Y, block, unlit);
            B.Block(level, "Tall wall (B | C)", TALL_WALL_MIN, FLOOR_BOTTOM, TALL_WALL_MAX, TALL_WALL_TOP, block, unlit);
            B.Block(level, "Dart ledge (feet y 6)", LEDGE_MIN, LEDGE_Y - 0.5f, LEDGE_MAX, LEDGE_Y, block, unlit);
            B.Block(level, "Floor C", TALL_WALL_MAX, FLOOR_BOTTOM, ROOM.xMax - 1f, 0f, block, unlit);
            B.Block(level, "Wall R", ROOM.xMax - 1f, FLOOR_BOTTOM, ROOM.xMax, ROOM.yMax, block, unlit);
        }

        /// <summary>A one-way platform: collider used by a PlatformEffector2D with Use One Way.</summary>
        private static void OneWay(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
            Sprite sprite, Material unlit)
        {
            B.Block(parent, name, xMin, yMin, xMax, yMax, sprite, unlit);
            GameObject go = parent.Find(name).gameObject;
            go.GetComponent<SpriteRenderer>().color = new Color32(0x9a, 0xb4, 0xc8, 0xff);
            go.GetComponent<BoxCollider2D>().usedByEffector = true;
            go.AddComponent<PlatformEffector2D>().useOneWay = true;
        }

        /// <summary>The room (reset when Tea runs out, pit, SafeGround), the camera rig, PlayerHealth and the HUD.</summary>
        private static PlayerHealth BuildVitals(in B.CombatCore core, RhythmEnemy[] enemies, in B.VitalsKit vitals,
            Sprite block, Material unlit)
        {
            if (core.Motor == null) return null;
            var world = new GameObject("World");
            Room room = B.BuildRoom(world.transform, "Room (AI sandbox)", ROOM, SPAWN, enemies);
            float pitMid = (PIT_MIN + PIT_MAX) * 0.5f;
            B.Hazard(room.transform, "Pit", HazardKind.Pit, new Vector2(pitMid, PIT_FLOOR + 0.75f),
                new Vector2(PIT_MAX - PIT_MIN, 1.5f));
            B.AssistZone(room.transform, "Assist zone (pit)", new Vector2(pitMid, -0.5f),
                new Vector2(PIT_MAX - PIT_MIN + 4f, 3f));
            foreach (float x in SAFE_GROUND_X)
            {
                var safeGo = new GameObject($"SafeGround x={x}");
                safeGo.transform.SetParent(room.transform, false);
                safeGo.transform.position = new Vector3(x, 0f, 0f);
                safeGo.AddComponent<SafeGround>();
                B.Box(safeGo.transform, "Marker (debug)", new Vector2(0f, 0.05f), new Vector2(0.5f, 0.1f), block, unlit, 4);
            }
            var tracker = world.AddComponent<RoomTracker>();
            B.SetRefs(tracker, "rooms", room);

            var gameCamera = B.BuildCameraRig(core.Motor, vitals.Camera, SPAWN, true, room);
            PlayerHealth health = B.BuildHealth(core.Player, core.Motor, core.Reader, core.Director, core.Scheduler,
                core.Glue, core.Binder, vitals, tracker, gameCamera);
            B.BuildHud(health);
            return health;
        }

        private static T Need<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException($"Missing {path}");
            return asset;
        }
    }
}
