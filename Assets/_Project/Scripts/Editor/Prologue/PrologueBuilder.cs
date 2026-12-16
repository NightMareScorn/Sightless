using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Prologue;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools.Prologue
{
    /// <summary>
    /// Builds <c>Scenes/Prologue.unity</c> (LD-01 spec A) once, from <see cref="PrologueMap"/>: the Ground and OneWay
    /// tilemaps (ART-06 courtyard Rule Tiles, no ash: the night is still burning), the Decor tilemap (the hall's columns, no
    /// collider; drawn over the beams and under every character), the arena walls (off), one Room / CameraRoom,
    /// the player and the combat / health / HUD / dialogue systems shared with the combat sandbox (without its debug
    /// layers: no F1 black, readout, sandbox keys or reach box), the five enemies (held, lead 1.5 s; the bandits hidden),
    /// the Elder, The Sect Leader (hidden), the burnt beam (prop_beam_burnt) and the cut placeholder, the embers
    /// (vfx_embers_fall), the fire (amb_prologue_fire sources with vfx_fire_loop flames), the darts in flight
    /// (vfx_dart_flight), the director, the end screen and the debug keys; then puts the scene at index 1 of the build list, after Bootstrap.
    /// After that the scene is edited by hand: building again asks before overwriting it.
    /// Menu: Sightless → Build Prologue. Batchmode: <see cref="BuildFromCommandLine"/> with <c>-overwrite</c>.
    /// </summary>
    public static class PrologueBuilder
    {
        /// <summary>The scene this builds.</summary>
        public const string SCENE_PATH = "Assets/_Project/Scenes/Prologue.unity";
        private const string BOOTSTRAP_PATH = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string SOLID_TILE_PATH = CourtyardRuleTileBuilder.SOLID_PATH;
        private const string ONE_WAY_TILE_PATH = CourtyardRuleTileBuilder.ONE_WAY_PATH;
        /// <summary>The beat 2-3 Saber (the Counter lesson): Saber Bandit data that guards outside its windows (DEV-26 Q8a).</summary>
        internal const string SABER_LESSON_PROFILE_PATH = "Assets/_Project/Data/Enemies/Enemy_SaberBandit_PrologueLesson.asset";
        /// <summary>
        /// The Prologue's own hits per combo (DEV-28 spec G), copies of the ordinary rhythms with only the hits changed:
        /// beats 2-3 Saber always 1, beat 4 Spearman 1, 2, 1, 2…, beat 5 Dart Thrower always 1, beat 6 bandits 1-2.
        /// </summary>
        internal const string PROLOGUE_SABER_RHYTHM_PATH = "Assets/_Project/Data/Attacks/Rhythm_Prologue_Saber.asset";
        internal const string PROLOGUE_SPEAR_RHYTHM_PATH = "Assets/_Project/Data/Attacks/Rhythm_Prologue_Spearman.asset";
        internal const string PROLOGUE_DARTS_RHYTHM_PATH = "Assets/_Project/Data/Attacks/Rhythm_Prologue_DartThrower.asset";
        internal const string PROLOGUE_BANDITS_RHYTHM_PATH = "Assets/_Project/Data/Attacks/Rhythm_Prologue_Bandits.asset";
        /// <summary>Tilemap names under the Grid.</summary>
        internal const string GROUND = "Ground", ONE_WAY = "OneWay", DECOR = "Decor";
        // Ground 0, OneWay 1, Decor 2; then the flames 3, the fallen beam 4, the Elder and enemies 5, the Disciple 10.
        internal const int DECOR_SORTING = 2;
        private const int FLAME_SORTING = 3;
        private const string PROLOGUE_CONFIG_PATH = "Assets/_Project/Data/Config/PrologueConfig.asset";
        private const string FIRE_PATH = "Assets/_Project/Audio/Ambience/amb_prologue_fire.ogg";
        // White, so a placeholder takes its palette colour as is (the grey block would darken it).
        private const string NEXT_SCENE = "Area1"; // loaded after P8-05 (LD-02)
        private const string WHITE_BLOCK_PATH = "Assets/_Project/Art/Placeholders/ph_block_white.png";
        // ART-05 Prologue props and VFX.
        private const string BEAM_SPRITE_PATH = "Assets/_Project/Art/Props/Prologue/prop_beam_burnt.png";
        private const string FIRE_SHEET_PATH = "Assets/_Project/Art/VFX/Prologue/vfx_fire_loop.png";
        private const string EMBERS_SHEET_PATH = "Assets/_Project/Art/VFX/Prologue/vfx_embers_fall.png";
        private const string DART_SHEET_PATH = "Assets/_Project/Art/VFX/Prologue/vfx_dart_flight.png";
        private const float FIRE_FPS = 8f, EMBERS_FPS = 8f, DART_FPS = 12f; // art bible §8

        private const float LEAD_TIME = 1.5f;              // spec E, plan Q2
        private const float WALL_TOP = 17f;                // plan Q6: up to y 16 and more
        private const float WALL_THICKNESS = 1f;
        private static readonly Rect ROOM = Rect.MinMaxRect(-1f, -1f, 172f, 17f); // plan Q1: roof B feet y 10 stays ≥ 2 u from the top
        private static readonly Vector2 ELDER_SIZE = new Vector2(0.8f, 1.6f);       // as tall as the Disciple
        /// <summary>An enemy's body fades out over this long once its Death clip has played (ART-05).</summary>
        private const float CORPSE_FADE_SECONDS = 2f;
        private static readonly Vector2 SECT_LEADER_SIZE = new Vector2(0.9f, 2.2f);
        private static readonly Vector2 SLASH_SIZE = new Vector2(1.6f, 0.15f);
        private static readonly float[] FIRE_X = { 10f, 45f, 82f, 145f };            // yard ×2, passage, burning hall
        // Flame tiles (x of the map column; feet on its GroundTop), two per fire source, within 4 u of it. Off the
        // Elder's / enemies' marks (E, e, L, R, B) and drawn behind every character; no collider, so nothing blocks the way.
        private static readonly int[] FLAME_TILES = { 7, 12, 43, 48, 80, 84, 141, 150 };
        private const float FIRE_VOLUME = 0.25f;
        private const float FIRE_MIN_DISTANCE = 2f;
        private const float FIRE_MAX_DISTANCE = 14f;
        private const int END_SCREEN_SORTING = 5;          // over the HUD (0), under the dialogue (10) so System lines show

        /// <summary>Builds the scene, asking first when it already exists.</summary>
        [MenuItem("Sightless/Build Prologue")]
        public static void BuildFromMenu()
        {
            if (File.Exists(SCENE_PATH) && !EditorUtility.DisplayDialog("Build Prologue",
                    "This overwrites Prologue.unity: every manual edit in it is lost.", "Overwrite", "Cancel"))
                return;
            Build();
        }

        /// <summary>
        /// Batchmode entry: <c>-executeMethod Sightless.EditorTools.Prologue.PrologueBuilder.BuildFromCommandLine</c>.
        /// Refuses to replace an existing scene unless <c>-overwrite</c> is on the command line.
        /// </summary>
        public static void BuildFromCommandLine()
        {
            try
            {
                if (File.Exists(SCENE_PATH) && !Environment.GetCommandLineArgs().Contains("-overwrite"))
                    throw new InvalidOperationException($"{SCENE_PATH} exists; pass -overwrite to replace it.");
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        internal static T Need<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException($"Missing {path}");
            return asset;
        }

        /// <summary>Builds and saves the scene.</summary>
        public static void Build()
        {
            PrologueMap map = PrologueMap.Load();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var judgement = Need<CombatJudgementConfig>(B.JUDGEMENT_PATH);
            var audio = Need<CombatAudioConfig>(B.AUDIO_CONFIG_PATH);
            var strikeConfig = Need<StrikeConfig>(B.STRIKE_CONFIG_PATH);
            var vitals = new B.VitalsKit(Need<PlayerHealthConfig>(B.HEALTH_CONFIG_PATH),
                Need<PlayerSoundsConfig>(B.PLAYER_SOUNDS_PATH), Need<CameraConfig>(B.CAMERA_CONFIG_PATH));
            var config = Need<PrologueConfig>(PROLOGUE_CONFIG_PATH);
            var unlit = Need<Material>(B.UNLIT_MATERIAL_PATH);
            var block = Need<Sprite>(B.BLOCK_TEXTURE_PATH);
            var white = Need<Sprite>(WHITE_BLOCK_PATH);
            PrologueLayout layout = PrologueLayout.Default;
            Vector2 spawn = layout.RespawnPoint(1) + new Vector2(0f, 0.01f);

            B.BuildMainCamera(spawn);
            BuildTiles(map);

            B.CombatCore core = B.BuildCombatCore(scene, spawn, strikeConfig, judgement, audio, block, unlit,
                strikeDebugVisual: false);

            // One room for the whole Prologue (spec D): no cut between sections, the respawn rule is the director's.
            var world = new GameObject("World");
            Room room = B.BuildRoom(world.transform, "Prologue room", ROOM, spawn, Array.Empty<RhythmEnemy>());
            var tracker = world.AddComponent<RoomTracker>();
            B.SetRefs(tracker, "rooms", room);
            GameCamera gameCamera = B.BuildCameraRig(core.Motor, vitals.Camera, spawn, false, room);
            PlayerHealth health = B.BuildHealth(core.Player, core.Motor, core.Reader, core.Director, core.Scheduler, core.Glue,
                core.Binder, vitals, tracker, gameCamera);
            B.BuildHud(health);
            B.DialogueKit dialogue = B.BuildDialogueCore(core.Reader, core.Director, health);
            BuildSystemLine(dialogue);

            Dictionary<PrologueEnemy, RhythmEnemy> enemies = BuildEnemies(map, layout, core.Director, block, unlit);
            ElderActor elder = BuildElder(map, layout, config, core.Motor, dialogue.Runner, unlit);
            Transform props = new GameObject("Prologue props").transform;
            GameObject sectLeader = Placeholder(props, "The Sect Leader", Marker(map, 'K'), SECT_LEADER_SIZE, HudPalette.Gold,
                white, unlit, 5);
            sectLeader.SetActive(false);
            GameObject beam = BuildBeam(props, Marker(map, 'B'), unlit);
            beam.SetActive(false);
            Transform dust = BuildDust(props, unlit);
            AudioSource crack = BuildCrackSource(props, layout);
            GameObject slash = Placeholder(props, "Slash", new Vector2(layout.elderGateX - 1f, layout.groundFeetY + 1f),
                SLASH_SIZE, HudPalette.Danger, white, unlit, 12);
            slash.SetActive(false);
            BuildFire(map, unlit);
            DressDarts(enemies[PrologueEnemy.DartThrower], unlit);

            var walls = BuildWalls(layout);
            PrologueEndScreen endScreen = BuildEndScreen();

            var directorGo = new GameObject("Prologue");
            var sfx = directorGo.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            var director = directorGo.AddComponent<PrologueDirector>();
            B.SetRef(director, "config", config);
            B.SetRef(director, "combat", core.Director);
            B.SetRef(director, "runner", dialogue.Runner);
            B.SetRef(director, "health", health);
            B.SetRef(director, "player", core.Player.transform);
            B.SetRef(director, "motor", core.Motor);
            B.SetRef(director, "hints", dialogue.Hints);
            B.SetRef(director, "callouts", dialogue.Callouts);
            B.SetRef(director, "gameCamera", gameCamera);
            B.SetRef(director, "elder", elder);
            B.SetRef(director, "endScreen", endScreen);
            B.SetRef(director, "saber", enemies[PrologueEnemy.Saber]);
            B.SetRef(director, "spearman", enemies[PrologueEnemy.Spearman]);
            B.SetRef(director, "dartThrower", enemies[PrologueEnemy.DartThrower]);
            B.SetRef(director, "banditLeft", enemies[PrologueEnemy.BanditLeft]);
            B.SetRef(director, "banditRight", enemies[PrologueEnemy.BanditRight]);
            B.SetRef(director, "sectLeader", sectLeader);
            B.SetRef(director, "beam", beam);
            B.SetRef(director, "dust", dust);
            B.SetRef(director, "crackSource", crack);
            B.SetRef(director, "slashFlash", slash);
            SpriteRenderer body = core.Player.GetComponentInChildren<SpriteRenderer>();
            B.SetRef(director, "discipleBody", body != null ? body.transform : null);
            B.SetRef(director, "sfx", sfx);
            var so = new SerializedObject(director);
            SerializedProperty list = so.FindProperty("arenaWalls");
            list.arraySize = walls.Count;
            for (int i = 0; i < walls.Count; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("arena").intValue = (int)walls[i].Key; // the value: PrologueArena skips 1 (B)
                list.GetArrayElementAtIndex(i).FindPropertyRelative("walls").objectReferenceValue = walls[i].Value;
            }
            SetClip(so, "sounds.bell", $"{B.PLACEHOLDER_DIR}/sfx_prologue_bell_ph.wav");
            SetClip(so, "sounds.beamCrack", $"{B.PLACEHOLDER_DIR}/sfx_beam_crack_ph.wav");
            SetClip(so, "sounds.beamFall", $"{B.PLACEHOLDER_DIR}/sfx_beam_fall_ph.wav");
            SetClip(so, "sounds.hitTaken", $"{B.PLACEHOLDER_DIR}/sfx_hit_taken_ph.wav");
            SetClip(so, "sounds.flute", $"{B.PLACEHOLDER_DIR}/sfx_prologue_flute_ph.wav");
            SetClip(so, "sounds.slash", $"{B.SFX_DIR}/sfx_whiff_a.wav");
            SetClip(so, "sounds.elderFall", $"{B.PLACEHOLDER_DIR}/sfx_elder_fall_ph.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
            B.SetRef(health, "respawnOverride", director);

            var debug = directorGo.AddComponent<PrologueDebug>();
            B.SetRef(debug, "director", director);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AddToBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log($"[PrologueBuilder] built {SCENE_PATH}");
        }

        private static Vector2 Marker(PrologueMap map, char c)
        {
            if (!map.Markers.TryGetValue(c, out Vector2 p)) throw new InvalidOperationException($"Map marker '{c}' missing.");
            return p;
        }

        private static void SetClip(SerializedObject so, string field, string path)
        {
            AudioClip clip = B.LoadClip(path);
            so.FindProperty(field).objectReferenceValue = clip;
        }

        /// <summary>Ground, OneWay and Decor tilemaps on a 1 u grid (spec A; plan §4; ART-06).</summary>
        private static void BuildTiles(PrologueMap map)
        {
            var solid = Need<TileBase>(SOLID_TILE_PATH);
            var oneWayTile = Need<TileBase>(ONE_WAY_TILE_PATH);
            var gridGo = new GameObject("Grid");
            gridGo.AddComponent<Grid>().cellSize = Vector3.one;

            Tilemap ground = Layer(gridGo.transform, GROUND, 0);
            foreach (Vector2Int c in map.Ground) ground.SetTile(new Vector3Int(c.x, c.y, 0), solid);
            var groundCollider = ground.gameObject.AddComponent<TilemapCollider2D>();
            groundCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            ground.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var groundComposite = ground.gameObject.AddComponent<CompositeCollider2D>();
            groundComposite.geometryType = CompositeCollider2D.GeometryType.Polygons;

            Tilemap oneWay = Layer(gridGo.transform, ONE_WAY, 1);
            foreach (Vector2Int c in map.OneWay) oneWay.SetTile(new Vector3Int(c.x, c.y, 0), oneWayTile);
            var oneWayCollider = oneWay.gameObject.AddComponent<TilemapCollider2D>();
            oneWayCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            oneWay.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var oneWayComposite = oneWay.gameObject.AddComponent<CompositeCollider2D>();
            oneWayComposite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            oneWayComposite.usedByEffector = true;
            oneWay.gameObject.AddComponent<PlatformEffector2D>().useOneWay = true;

            PaintColumns(Layer(gridGo.transform, DECOR, DECOR_SORTING), map.Columns);
        }

        /// <summary>
        /// Paints the map's columns on <paramref name="decor"/> (cleared first): the lowest <c>!</c> of a column is
        /// COLUMN_FOOT, the rest COLUMN_SHAFT, and the beam cell above the top one gets COLUMN_HEAD (its empty top 8 px are
        /// the beam's). Plain tiles without collider (art bible §6: scenery never reads as an obstacle).
        /// </summary>
        internal static void PaintColumns(Tilemap decor, HashSet<Vector2Int> columns)
        {
            var head = Need<TileBase>(CourtyardRuleTileBuilder.COLUMN_HEAD_PATH);
            var shaft = Need<TileBase>(CourtyardRuleTileBuilder.COLUMN_SHAFT_PATH);
            var foot = Need<TileBase>(CourtyardRuleTileBuilder.COLUMN_FOOT_PATH);
            decor.ClearAllTiles();
            foreach (Vector2Int c in columns)
            {
                bool lowest = !columns.Contains(c + Vector2Int.down);
                decor.SetTile(new Vector3Int(c.x, c.y, 0), lowest ? foot : shaft);
                if (!columns.Contains(c + Vector2Int.up)) decor.SetTile(new Vector3Int(c.x, c.y + 1, 0), head);
            }
        }

        internal static Tilemap Layer(Transform grid, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = order;
            return map;
        }

        /// <summary>Two invisible walls per arena, inner faces on the section's edges, off at start (spec D; plan Q6).</summary>
        private static List<KeyValuePair<PrologueArena, GameObject>> BuildWalls(PrologueLayout layout)
        {
            var parent = new GameObject("Arena walls").transform;
            var list = new List<KeyValuePair<PrologueArena, GameObject>>();
            foreach (PrologueArena arena in PrologueEnums.AllArenas)
            {
                Vector2 edges = layout.Edges(arena);
                var go = new GameObject($"Walls {arena}");
                go.transform.SetParent(parent, false);
                Wall(go.transform, "Wall L", edges.x - WALL_THICKNESS * 0.5f, layout.groundFeetY);
                Wall(go.transform, "Wall R", edges.y + WALL_THICKNESS * 0.5f, layout.groundFeetY);
                go.SetActive(false);
                list.Add(new KeyValuePair<PrologueArena, GameObject>(arena, go));
            }
            return list;
        }

        private static void Wall(Transform parent, string name, float centerX, float bottom)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(centerX, (bottom + WALL_TOP) * 0.5f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(WALL_THICKNESS, WALL_TOP - bottom);
        }

        /// <summary>
        /// The five enemies, held. The Saber and the Spearman stand hidden at their entry x in arena A (they come in at beats 2
        /// and 4; LD-01 fix 1); the Dart Thrower on its roof (map D); the bandits hidden at the map's L / R.
        /// </summary>
        private static Dictionary<PrologueEnemy, RhythmEnemy> BuildEnemies(PrologueMap map, PrologueLayout layout,
            CombatDirector director, Sprite block, Material unlit)
        {
            var saberAttack = Need<AttackDefinition>(B.ATTACK_PATH);
            var saberRhythm = PrologueRhythm(PROLOGUE_SABER_RHYTHM_PATH, B.RHYTHM_PATH, 1, 1);
            var banditsRhythm = PrologueRhythm(PROLOGUE_BANDITS_RHYTHM_PATH, B.RHYTHM_PATH, 1, 2);
            var saberProfile = Need<EnemyCombatProfile>(B.SABER_PROFILE_PATH);
            // The beat 2-3 Saber teaches Perfect → Counter: it guards Strikes outside its windows like the boss, so the
            // lesson cannot be skipped by striking at random (DEV-26 Q8a). The beat 6 bandits are ordinary Sabers.
            var lessonProfile = Need<EnemyCombatProfile>(SABER_LESSON_PROFILE_PATH);
            var parent = new GameObject("Enemies").transform;
            Vector2 Feet(float x) => new Vector2(x, layout.groundFeetY);
            var kits = new (PrologueEnemy who, Vector2 at, B.EnemyKit kit)[]
            {
                (PrologueEnemy.Saber, Feet(layout.saberEntryX), new B.EnemyKit(typeof(SaberBandit), "Saber Bandit", 0f, 0f,
                    saberAttack, saberRhythm, lessonProfile, false)),
                (PrologueEnemy.Spearman, Feet(layout.spearmanEntryX), new B.EnemyKit(typeof(Spearman), "Spearman", 0f, 0f,
                    Need<AttackDefinition>(B.SPEAR_ATTACK_PATH),
                    PrologueRhythm(PROLOGUE_SPEAR_RHYTHM_PATH, B.SPEAR_RHYTHM_PATH, 1, 2, 1, 2),
                    Need<EnemyCombatProfile>(B.SPEAR_PROFILE_PATH), false)),
                (PrologueEnemy.DartThrower, Marker(map, 'D'), new B.EnemyKit(typeof(DartThrower), "Dart Thrower", 0f, 0f,
                    Need<AttackDefinition>(B.DARTS_ATTACK_PATH),
                    PrologueRhythm(PROLOGUE_DARTS_RHYTHM_PATH, B.DARTS_RHYTHM_PATH, 1, 1),
                    Need<EnemyCombatProfile>(B.DARTS_PROFILE_PATH), true)),
                (PrologueEnemy.BanditLeft, Marker(map, 'L'), new B.EnemyKit(typeof(SaberBandit), "Saber Bandit L", 0f, 0f,
                    saberAttack, banditsRhythm, saberProfile, false)),
                (PrologueEnemy.BanditRight, Marker(map, 'R'), new B.EnemyKit(typeof(SaberBandit), "Saber Bandit R", 0f, 0f,
                    saberAttack, banditsRhythm, saberProfile, false)),
            };
            var result = new Dictionary<PrologueEnemy, RhythmEnemy>();
            foreach (var (who, at, kit) in kits)
            {
                RhythmEnemy enemy = B.Enemy(kit, director, block, unlit);
                enemy.transform.SetParent(parent, true);
                enemy.transform.position = new Vector3(at.x, at.y, 0f);
                DressEnemy(enemy, parent, unlit);
                var so = new SerializedObject(enemy);
                so.FindProperty("leadTimeOverrideSeconds").floatValue = LEAD_TIME;
                so.FindProperty("held").boolValue = true; // the director releases each one at its beat
                so.ApplyModifiedPropertiesWithoutUndo();
                result[who] = enemy;
            }
            return result;
        }

        /// <summary>
        /// A Prologue rhythm (DEV-28 spec G): loads it, or creates it as a copy of <paramref name="templatePath"/> (same
        /// delays and gap) with hits <paramref name="minHits"/>-<paramref name="maxHits"/> or the fixed
        /// <paramref name="pattern"/>. The asset is the source of truth afterwards.
        /// </summary>
        private static EnemyRhythm PrologueRhythm(string path, string templatePath, int minHits, int maxHits,
            params int[] pattern)
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyRhythm>(path);
            if (existing != null) return existing;
            EnemyRhythm rhythm = UnityEngine.Object.Instantiate(Need<EnemyRhythm>(templatePath));
            var so = new SerializedObject(rhythm);
            so.FindProperty("minHits").intValue = minHits;
            so.FindProperty("maxHits").intValue = maxHits;
            SerializedProperty p = so.FindProperty("hitPattern");
            p.arraySize = pattern.Length;
            for (int i = 0; i < pattern.Length; i++) p.GetArrayElementAtIndex(i).intValue = pattern[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(rhythm, path);
            return rhythm;
        }

        /// <summary>
        /// The Elder: ElderActor (no collider; walkable ranges from ELDER_SIZE as before) and its body, a chr_elder sprite
        /// (pivot Bottom, feet on the root) drawn by ElderAnimationDriver with Elder.controller.
        /// </summary>
        private static ElderActor BuildElder(PrologueMap map, PrologueLayout layout, PrologueConfig config,
            PlayerMotor disciple, Sightless.Dialogue.DialogueRunner runner, Material unlit)
        {
            var go = new GameObject("Elder");
            go.transform.position = new Vector3(layout.ElderRespawnX(1), layout.groundFeetY, 0f);
            NpcAnimatorBuilder.CharacterSpec spec = NpcAnimatorBuilder.ELDER;
            SpriteRenderer body = SpriteChild(go.transform, "Body (chr_elder)", Vector2.zero,
                NpcAnimatorBuilder.FirstSprite(spec), unlit, 5);
            Animator animator = AddAnimator(body, spec);
            var elder = go.AddComponent<ElderActor>();
            B.SetRef(elder, "config", config);
            B.SetRef(elder, "disciple", disciple);
            var driver = go.AddComponent<ElderAnimationDriver>();
            B.SetRef(driver, "actor", elder);
            B.SetRef(driver, "animator", animator);
            B.SetRef(driver, "sprite", body);
            B.SetRef(driver, "runner", runner);
            B.SetRefs(driver, "clips", NpcAnimatorBuilder.Clips(spec));
            var so = new SerializedObject(elder);
            so.FindProperty("groundY").floatValue = layout.groundFeetY;
            SerializedProperty walk = so.FindProperty("walkable");
            List<Vector2> segments = map.FloorSegments(ELDER_SIZE.x * 0.5f);
            walk.arraySize = segments.Count;
            for (int i = 0; i < segments.Count; i++) walk.GetArrayElementAtIndex(i).vector2Value = segments[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return elder;
        }

        internal static Animator AddAnimator(SpriteRenderer body, NpcAnimatorBuilder.CharacterSpec spec)
        {
            var animator = body.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = NpcAnimatorBuilder.Controller(spec);
            animator.speed = 0f; // the driver sets state and frame from the game clock
            return animator;
        }

        private static NpcAnimatorBuilder.CharacterSpec SpecOf(RhythmEnemy enemy) =>
            enemy is Spearman ? NpcAnimatorBuilder.SPEAR
            : enemy is DartThrower ? NpcAnimatorBuilder.DART
            : NpcAnimatorBuilder.SABER;

        /// <summary>
        /// Swaps an enemy's placeholder box for its sprite (pivot Bottom, feet on the root; reach box and every timing
        /// untouched): the sandbox body becomes a 1:1 sprite with an Animator, driven by EnemyAnimationDriver; tinting off;
        /// the Spearman's placeholder spear removed (the sprite carries it); the Tell glint's head height set to the top of the
        /// first idle frame (SpriteMeasure). A death body, sibling of the enemy (the enemy
        /// is switched off when it dies), plays the Death clip where it fell.
        /// </summary>
        internal static void DressEnemy(RhythmEnemy enemy, Transform parent, Material unlit)
        {
            NpcAnimatorBuilder.CharacterSpec spec = SpecOf(enemy);
            var so = new SerializedObject(enemy);
            var body = so.FindProperty("body").objectReferenceValue as SpriteRenderer;
            if (body == null) throw new InvalidOperationException($"{enemy.name} has no body.");
            body.name = $"Body ({spec.Prefix})";
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = Vector3.one;
            body.sprite = NpcAnimatorBuilder.FirstSprite(spec);
            body.color = Color.white;
            body.sharedMaterial = unlit;
            Animator animator = AddAnimator(body, spec);
            so.FindProperty("tintBody").boolValue = false;
            if (enemy is Spearman)
            {
                var spear = so.FindProperty("spear").objectReferenceValue as Transform;
                if (spear != null) UnityEngine.Object.DestroyImmediate(spear.gameObject);
                so.FindProperty("spear").objectReferenceValue = null;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // DEV-27: the glint sits over the real head, measured from the first idle frame (fixed per enemy kind).
            var glint = enemy.GetComponent<EnemyTellGlint>();
            if (glint == null) throw new InvalidOperationException($"{enemy.name} has no Tell glint.");
            var gso = new SerializedObject(glint);
            gso.FindProperty("headHeight").floatValue = SpriteMeasure.OpaqueTop(body.sprite);
            gso.ApplyModifiedPropertiesWithoutUndo();

            var deathGo = new GameObject($"{enemy.name} (death)");
            deathGo.transform.SetParent(parent, false);
            deathGo.transform.position = enemy.transform.position;
            var deathSprite = deathGo.AddComponent<SpriteRenderer>();
            deathSprite.sprite = body.sprite;
            deathSprite.sharedMaterial = unlit;
            deathSprite.sortingOrder = body.sortingOrder;
            var deathAnimator = deathGo.AddComponent<Animator>();
            deathAnimator.runtimeAnimatorController = animator.runtimeAnimatorController;
            AnimationClip deathClip = NpcAnimatorBuilder.Clips(spec)[(int)EnemyAnim.Death];
            deathGo.AddComponent<CorpseFade>().Configure(deathClip.length, CORPSE_FADE_SECONDS);
            deathGo.SetActive(false);

            var driver = enemy.gameObject.AddComponent<EnemyAnimationDriver>();
            B.SetRef(driver, "enemy", enemy);
            B.SetRef(driver, "animator", animator);
            B.SetRef(driver, "sprite", body);
            B.SetRefs(driver, "clips", NpcAnimatorBuilder.Clips(spec));
            B.SetRef(driver, "deathBody", deathAnimator);
            var dso = new SerializedObject(driver);
            dso.FindProperty("releaseAtTell2").boolValue = enemy is DartThrower;
            dso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Placeholder(Transform parent, string name, Vector2 feet, Vector2 size, Color color,
            Sprite block, Material unlit, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(feet.x, feet.y, 0f);
            SpriteRenderer sr = B.Box(go.transform, "Body (placeholder)", new Vector2(0f, size.y * 0.5f), size, block, unlit,
                order);
            sr.color = color;
            return go;
        }

        /// <summary>
        /// The slices of a sheet in frame order (<c>_0</c> to <c>_n</c>, PixelArtImportPostprocessor), or its one sprite.
        /// </summary>
        internal static Sprite[] Strip(string path)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => FrameIndex(s.name)).ToArray();
            if (sprites.Length == 0) throw new InvalidOperationException($"Missing sprites in {path}");
            return sprites;
        }

        private static int FrameIndex(string spriteName)
        {
            int cut = spriteName.LastIndexOf('_');
            return cut >= 0 && int.TryParse(spriteName.Substring(cut + 1), out int i) ? i : 0;
        }

        internal static SpriteRenderer SpriteChild(Transform parent, string name, Vector2 localPosition, Sprite sprite,
            Material unlit, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = unlit;
            sr.sortingOrder = order;
            return sr;
        }

        private static void Animate(SpriteRenderer sr, Sprite[] frames, float fps, bool loop, int startFrame)
        {
            sr.sprite = frames[startFrame % frames.Length];
            sr.gameObject.AddComponent<SpriteFrameLoop>().Configure(frames, fps, loop, startFrame);
        }

        /// <summary>
        /// Beat 7's fallen beam: prop_beam_burnt at its own size (95×12 px = 2.97 × 0.375 u at 32 PPU, scale 1, sharp
        /// pixels), pivot Center lifted by half its height so its bottom sits on the root (the floor) as before. Hidden until
        /// it falls. Visual only: no collider (the placeholder had none).
        /// </summary>
        private static GameObject BuildBeam(Transform parent, Vector2 feet, Material unlit)
        {
            var go = new GameObject("Fallen beam");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(feet.x, feet.y, 0f);
            var sprite = Need<Sprite>(BEAM_SPRITE_PATH);
            SpriteChild(go.transform, "Body (prop_beam_burnt)", new Vector2(0f, sprite.bounds.size.y * 0.5f), sprite, unlit, 4);
            return go;
        }

        /// <summary>
        /// Beat 7's embers (Q-F11): one vfx_embers_fall strip played once at 8 fps, hidden until the crack; the director
        /// drops the root and hides it after.
        /// </summary>
        private static Transform BuildDust(Transform parent, Material unlit)
        {
            var go = new GameObject("Dust (embers)");
            go.transform.SetParent(parent, false);
            SpriteRenderer sr = SpriteChild(go.transform, "Embers", Vector2.zero, null, unlit, 12);
            Animate(sr, Strip(EMBERS_SHEET_PATH), EMBERS_FPS, false, 0);
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>
        /// The Dart Thrower's darts in flight: vfx_dart_flight looping at 12 fps on its dartVisual (the DartThrower flips
        /// it to the flight direction). Replaces the sandbox's grey block.
        /// </summary>
        internal static void DressDarts(RhythmEnemy thrower, Material unlit)
        {
            var so = new SerializedObject(thrower);
            var visual = so.FindProperty("dartVisual").objectReferenceValue as Transform;
            if (visual == null) throw new InvalidOperationException("Dart Thrower has no dartVisual.");
            visual.name = "Reflected darts (vfx_dart_flight)";
            visual.localScale = Vector3.one;
            var sr = visual.GetComponent<SpriteRenderer>();
            sr.sharedMaterial = unlit;
            Animate(sr, Strip(DART_SHEET_PATH), DART_FPS, true, 0);

            // The volley thrown at the Disciple: same strip, its own renderer, shown by DartThrower from Tell 2 to T.
            var thrown = new GameObject("Thrown darts (vfx_dart_flight)");
            thrown.transform.SetParent(visual.parent, false);
            var tsr = thrown.AddComponent<SpriteRenderer>();
            tsr.sharedMaterial = unlit;
            tsr.sortingLayerID = sr.sortingLayerID;
            tsr.sortingOrder = sr.sortingOrder;
            Animate(tsr, Strip(DART_SHEET_PATH), DART_FPS, true, 0);
            thrown.SetActive(false);
            so.FindProperty("thrownVisual").objectReferenceValue = thrown.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Beat 7's crack: a 3D source the director moves above the Elder (heard before it is seen).</summary>
        private static AudioSource BuildCrackSource(Transform parent, PrologueLayout layout)
        {
            var go = new GameObject("Crack (3D)");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(layout.elderLeadX, layout.groundFeetY + 4f, 0f);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = FIRE_MIN_DISTANCE;
            src.maxDistance = FIRE_MAX_DISTANCE;
            return src;
        }

        /// <summary>
        /// Fire loops placed in the yard, the passage and the burning hall (spec H). No mixer group yet (DEV-11). Beside them,
        /// vfx_fire_loop flames looping at 8 fps, each one starting on another frame, behind every character.
        /// </summary>
        private static void BuildFire(PrologueMap map, Material unlit)
        {
            var clip = Need<AudioClip>(FIRE_PATH);
            var parent = new GameObject("Fire (ambience)").transform;
            Sprite[] flames = Strip(FIRE_SHEET_PATH);
            var flameRoot = new GameObject("Flames (vfx_fire_loop)").transform;
            flameRoot.SetParent(parent, false);
            for (int i = 0; i < FLAME_TILES.Length; i++)
            {
                int x = FLAME_TILES[i];
                int top = map.GroundTop(x);
                if (top == int.MinValue) throw new InvalidOperationException($"Flame tile x={x} has no ground.");
                SpriteRenderer sr = SpriteChild(flameRoot, $"Flame x={x}", new Vector2(x + 0.5f, top), null, unlit,
                    FLAME_SORTING);
                Animate(sr, flames, FIRE_FPS, true, i % flames.Length);
            }
            foreach (float x in FIRE_X)
            {
                var go = new GameObject($"Fire x={x}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(x, 2f, 0f);
                var src = go.AddComponent<AudioSource>();
                src.clip = clip;
                src.loop = true;
                src.playOnAwake = true;
                src.volume = FIRE_VOLUME;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = FIRE_MIN_DISTANCE;
                src.maxDistance = FIRE_MAX_DISTANCE;
            }
        }

        /// <summary>System lines: white text centred on a black screen, in the dialogue canvas (LD-01 step 4).</summary>
        private static void BuildSystemLine(B.DialogueKit kit)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject("System line", typeof(RectTransform));
            root.transform.SetParent(kit.Canvas.transform, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.SetAsFirstSibling();
            B.UiImage(rect, Color.black);
            Text text = B.UiText(B.Stretch(rect, "Text", 32), font, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.text = string.Empty;
            root.SetActive(false);
            B.SetRef(kit.View, "systemRoot", root);
            B.SetRef(kit.View, "systemText", text);
        }

        private static PrologueEndScreen BuildEndScreen()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("End screen");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = END_SCREEN_SORTING;
            go.AddComponent<PixelCanvasScaler>();
            var rect = (RectTransform)go.transform;
            RectTransform blackRect = B.Stretch(rect, "Black", 0);
            Image black = B.UiImage(blackRect, new Color(0f, 0f, 0f, 0f));
            Text text = B.UiText(B.Stretch(blackRect, "Text (temporary, not dialogue)", 32), font, TextAnchor.MiddleCenter);
            text.color = HudPalette.MistGrey;
            text.text = string.Empty;
            text.gameObject.SetActive(false);
            blackRect.gameObject.SetActive(false);
            var screen = go.AddComponent<PrologueEndScreen>();
            B.SetRef(screen, "black", black);
            B.SetRef(screen, "endText", text);
            var so = new SerializedObject(screen);
            so.FindProperty("nextScene").stringValue = NEXT_SCENE;
            so.ApplyModifiedPropertiesWithoutUndo();
            return screen;
        }

        /// <summary>Bootstrap at 0, the Prologue at 1, any other scene after them (spec A; plan Q19).</summary>
        private static void AddToBuildList()
        {
            var rest = EditorBuildSettings.scenes.Where(s => s.path != BOOTSTRAP_PATH && s.path != SCENE_PATH);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BOOTSTRAP_PATH, true),
                new EditorBuildSettingsScene(SCENE_PATH, true),
            }.Concat(rest).ToArray();
        }
    }
}
