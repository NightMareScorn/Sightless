using System;
using System.Collections.Generic;
using System.Linq;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds Sandbox/DreamLoopSandbox (DEV-14 spec F): the dream loop, the Shrines, a shortcut door, the teapot and spikes,
    /// in greybox tiles, before the Area 1 background (ART-08; solid Night below the upper floor). Upper floor top at y 0, lower floor top at y −12 (12 u: a jump and a double jump reach 6 u, so the
    /// hole cannot be climbed back). Left to right, one <see cref="Room"/> each:
    /// <list type="number">
    /// <item><b>Ash Shrine</b> (x 0–16): no enemy, where the Disciple starts and wakes.</item>
    /// <item><b>Saber</b> (x 16–44): one Saber Bandit with AI, patrolling 24–38.</item>
    /// <item><b>Spike pit</b> (x 44–60): a pit 5 u wide and 2 u deep, its bottom a strip of 5 spikes; SafeGround on both
    /// edges.</item>
    /// <item><b>Courtyard Shrine</b> (x 60–80): the Shrine at 64, a hole at 72–74 down to the lower floor, and on the right
    /// wall a shortcut door (79–80) that opens from the right only.</item>
    /// <item><b>Lower floor</b>: the teapot in a side room on the left (55–70), one Spearman with AI (patrol 84–96), steps
    /// 3 u apart at 104–112 back up to y 0; from there an upper corridor (80–104) leads left to the open side of the door.</item>
    /// <item><b>Dart ledge</b> (x 113–140): a Dart Thrower on a ledge at feet y 4; then the <b>Gate Shrine</b> (x 140–157),
    /// the rest Shrine.</item>
    /// </list>
    /// Player, camera rig, combat director, HUD with the Shrine menu and the screen fade, health keys (F5/F6/F7) and the
    /// dream loop readout (Editor only). Shared data assets are created only when missing. The scene is rebuilt every time;
    /// never edit it by hand. Menu: Sightless → Build Dream Loop Sandbox.
    /// </summary>
    public static class DreamLoopSandboxBuilder
    {
        internal const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/DreamLoopSandbox.unity";
        /// <summary>Sounds of Shrines, doors and the teapot (DEV-14), created on first build.</summary>
        internal const string WORLD_SOUNDS_PATH = "Assets/_Project/Data/Config/WorldSoundsConfig.asset";
        private const string SHRINE_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_shrine.png";
        private const string DOOR_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_shortcut_door.png";
        private const string TEAPOT_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_teapot.png";
        private const string PROMPT_SPRITE_PATH = "Assets/_Project/Art/UI/_placeholder/ui_prompt_e_ph.png";

        /// <summary>Ids used by the scene (the loop remembers things by them).</summary>
        internal const string ASH_ID = "ash", COURTYARD_ID = "courtyard", GATE_ID = "gate";
        internal const string DOOR_ID = "door_courtyard_lower", TEAPOT_ID = "teapot_lower";

        private const float TOP = 11f;           // top of every upper room (no ceiling: 11 u is out of reach)
        private const float LOWER_Y = -12f;      // lower floor top
        private const float BOTTOM = -13f;
        private const float GROUND_Y = -1f;      // underside of the upper floor: no sky below it

        // Rooms (xMin, yMin, xMax, yMax).
        private static readonly Rect ASH_ROOM = Rect.MinMaxRect(-1f, -1f, 16f, TOP);
        private static readonly Rect SABER_ROOM = Rect.MinMaxRect(16f, -1f, 44f, TOP);
        private static readonly Rect PIT_ROOM = Rect.MinMaxRect(44f, -3f, 60f, TOP);
        private static readonly Rect COURTYARD_ROOM = Rect.MinMaxRect(60f, -1f, 80f, TOP);
        private static readonly Rect TEAPOT_ROOM = Rect.MinMaxRect(55f, BOTTOM, 70f, -1f);
        private static readonly Rect SPEAR_ROOM = Rect.MinMaxRect(70f, BOTTOM, 104f, -1f);
        private static readonly Rect CLIMB_ROOM = Rect.MinMaxRect(104f, BOTTOM, 113f, TOP);
        private static readonly Rect CORRIDOR_ROOM = Rect.MinMaxRect(80f, -1f, 104f, TOP);
        private static readonly Rect DART_ROOM = Rect.MinMaxRect(113f, -1f, 140f, TOP);
        private static readonly Rect GATE_ROOM = Rect.MinMaxRect(140f, -1f, 157f, TOP);

        private const float ASH_X = 6f, COURTYARD_X = 64f, GATE_X = 148f;
        private const float PIT_MIN = 50f, PIT_MAX = 55f, PIT_FLOOR = -2f;
        private const int SPIKE_TILES = 5;
        private const float HOLE_MIN = 72f, HOLE_MAX = 74f;
        private const float DOOR_X = 79.5f;
        private const float TEAPOT_X = 59f;
        private const float LEDGE_MIN = 124f, LEDGE_MAX = 128f, LEDGE_Y = 4f;
        private static readonly Vector2 SPAWN = new Vector2(ASH_X, 0.01f);

        /// <summary>Creates missing assets and rebuilds the scene.</summary>
        [MenuItem("Sightless/Build Dream Loop Sandbox")]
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
            var audio = Need<CombatAudioConfig>(B.AUDIO_CONFIG_PATH);
            var strikeConfig = Need<StrikeConfig>(B.STRIKE_CONFIG_PATH);
            var vitals = new B.VitalsKit(Need<PlayerHealthConfig>(B.HEALTH_CONFIG_PATH),
                Need<PlayerSoundsConfig>(B.PLAYER_SOUNDS_PATH), Need<CameraConfig>(B.CAMERA_CONFIG_PATH));
            var unlit = Need<Material>(B.UNLIT_MATERIAL_PATH);
            var block = Need<Sprite>(B.BLOCK_TEXTURE_PATH);
            EnemyAiConfig aiConfig = B.GetOrCreate<EnemyAiConfig>(AiSandboxBuilder.AI_CONFIG_PATH);
            WorldSoundsConfig sounds = WorldSounds();
            Sprite[] shrineSprites = Sheet(SHRINE_SPRITE_PATH, 2);
            Sprite[] doorSprites = Sheet(DOOR_SPRITE_PATH, 2);
            var teapotSprite = Need<Sprite>(TEAPOT_SPRITE_PATH);
            var promptSprite = Need<Sprite>(PROMPT_SPRITE_PATH);

            B.BuildMainCamera(SPAWN);
            BuildLevel(block, unlit);
            WorldPrefabBuilder.PlaceBackground(Vector2.zero, GROUND_Y);

            B.CombatCore core = B.BuildCombatCore(scene, SPAWN, strikeConfig, judgement, audio, block, unlit,
                strikeDebugVisual: true);
            CombatDirector director = core.Director;
            if (core.Motor == null) throw new InvalidOperationException("The Dream Loop Sandbox needs the Player prefab.");

            // Enemies.
            var enemyParent = new GameObject("Enemies").transform;
            RhythmEnemy saber = Enemy(enemyParent, Kit(typeof(SaberBandit), "Saber (AI)", saberAttack, saberRhythm, saberProfile),
                director, block, unlit, new Vector2(31f, 0f));
            AddAi(saber, aiConfig, 24f, 38f, -1);
            RhythmEnemy spear = Enemy(enemyParent, Kit(typeof(Spearman), "Spearman (AI, lower floor)", spearAttack, spearRhythm,
                spearProfile), director, block, unlit, new Vector2(90f, LOWER_Y));
            AddAi(spear, aiConfig, 84f, 96f, -1);
            RhythmEnemy darts = Enemy(enemyParent, Kit(typeof(DartThrower), "Dart Thrower (ledge)", dartsAttack, dartsRhythm,
                dartsProfile), director, block, unlit, new Vector2((LEDGE_MIN + LEDGE_MAX) * 0.5f, LEDGE_Y));

            // Rooms.
            var world = new GameObject("World");
            Room ash = B.BuildRoom(world.transform, "1 Ash Shrine", ASH_ROOM, new Vector2(1f, 0.01f), Array.Empty<RhythmEnemy>());
            Room saberRoom = B.BuildRoom(world.transform, "2 Saber", SABER_ROOM, new Vector2(17f, 0.01f), new[] { saber });
            Room pit = B.BuildRoom(world.transform, "3 Spike pit", PIT_ROOM, new Vector2(45f, 0.01f), Array.Empty<RhythmEnemy>());
            Room courtyard = B.BuildRoom(world.transform, "4 Courtyard Shrine", COURTYARD_ROOM, new Vector2(61f, 0.01f),
                Array.Empty<RhythmEnemy>());
            Room teapotRoom = B.BuildRoom(world.transform, "5 Lower: teapot", TEAPOT_ROOM, new Vector2(66f, LOWER_Y + 0.01f),
                Array.Empty<RhythmEnemy>());
            Room spearRoom = B.BuildRoom(world.transform, "6 Lower: Spearman", SPEAR_ROOM, new Vector2(73f, LOWER_Y + 0.01f),
                new[] { spear });
            Room climb = B.BuildRoom(world.transform, "7 Climb", CLIMB_ROOM, new Vector2(105f, LOWER_Y + 0.01f),
                Array.Empty<RhythmEnemy>());
            Room corridor = B.BuildRoom(world.transform, "8 Upper corridor", CORRIDOR_ROOM, new Vector2(103f, 0.01f),
                Array.Empty<RhythmEnemy>());
            Room dartRoom = B.BuildRoom(world.transform, "9 Dart ledge", DART_ROOM, new Vector2(114f, 0.01f), new[] { darts });
            Room gate = B.BuildRoom(world.transform, "10 Gate Shrine", GATE_ROOM, new Vector2(141f, 0.01f),
                Array.Empty<RhythmEnemy>());
            Room[] rooms = { ash, saberRoom, pit, courtyard, teapotRoom, spearRoom, climb, corridor, dartRoom, gate };

            // Spike pit: the prefab, SafeGround on both edges, coyote help around it.
            WorldPrefabBuilder.PlaceSpikes(pit.transform, new Vector2((PIT_MIN + PIT_MAX) * 0.5f, PIT_FLOOR), SPIKE_TILES);
            B.AssistZone(pit.transform, "Assist zone (spike pit)", new Vector2((PIT_MIN + PIT_MAX) * 0.5f, -0.5f),
                new Vector2(PIT_MAX - PIT_MIN + 4f, 3f));
            SafeGround(pit.transform, PIT_MIN - 3f, 0f, block, unlit);
            SafeGround(pit.transform, PIT_MAX + 3f, 0f, block, unlit);

            var tracker = world.AddComponent<RoomTracker>();
            B.SetRefs(tracker, "rooms", rooms.Cast<UnityEngine.Object>().ToArray());

            GameCamera gameCamera = B.BuildCameraRig(core.Motor, vitals.Camera, SPAWN, true, rooms);
            PlayerHealth health = B.BuildHealth(core.Player, core.Motor, core.Reader, director, core.Scheduler, core.Glue,
                core.Binder, vitals, tracker, gameCamera);
            var sensor = core.Player.GetComponent<PlayerHazardSensor>();
            B.BuildHud(health);

            // Dream loop, Shrines, door, teapot.
            var loopGo = new GameObject("Dream Loop");
            var loop = loopGo.AddComponent<DreamLoop>();
            Shrine ashShrine = Shrine(ash.transform, ASH_ID, "Ash Shrine", 0, ShrineKind.Ash, ASH_X, shrineSprites, promptSprite, unlit);
            Shrine courtyardShrine = Shrine(courtyard.transform, COURTYARD_ID, "Courtyard Shrine", 1, ShrineKind.Waypoint,
                COURTYARD_X, shrineSprites, promptSprite, unlit);
            Shrine gateShrine = Shrine(gate.transform, GATE_ID, "Gate Shrine", 2, ShrineKind.Rest, GATE_X, shrineSprites,
                promptSprite, unlit);
            B.SetRefs(loop, "shrines", ashShrine, courtyardShrine, gateShrine);
            B.SetRef(loop, "rooms", tracker);
            B.SetRef(loop, "combat", director);
            B.SetRef(health, "dreamLoop", loop);

            var interactor = loopGo.AddComponent<ShrineInteractor>();
            B.SetRef(interactor, "loop", loop);
            B.SetRef(interactor, "health", health);
            B.SetRef(interactor, "sensor", sensor);
            B.SetRef(interactor, "input", core.Reader);
            B.SetRef(interactor, "sounds", sounds);
            B.SetRef(interactor, "scheduler", core.Scheduler);

            ScreenFader fader = BuildFader(health);
            var teleporter = loopGo.AddComponent<ShrineTeleporter>();
            B.SetRef(teleporter, "health", health);
            B.SetRef(teleporter, "motor", core.Motor);
            B.SetRef(teleporter, "combat", director);
            B.SetRef(teleporter, "rooms", tracker);
            B.SetRef(teleporter, "gameCamera", gameCamera);
            B.SetRef(teleporter, "fader", fader);
            BuildMenu(interactor, loop, teleporter, health, core.Reader);

            ShortcutDoor door = Door(courtyard.transform, loop, sensor, core.Reader, sounds, core.Scheduler, doorSprites, unlit);
            Teapot teapot = TeapotAt(teapotRoom.transform, loop, health, sensor, sounds, audio, core.Scheduler, teapotSprite, unlit);

            var keys = director.gameObject.AddComponent<HealthSandboxKeys>();
            B.SetRef(keys, "health", health);
            var readout = loopGo.AddComponent<DreamLoopReadout>();
            B.SetRef(readout, "loop", loop);
            B.SetRef(readout, "health", health);
            B.SetRefs(readout, "doors", door);
            B.SetRefs(readout, "teapots", teapot);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DreamLoopSandboxBuilder] built {SCENE_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.DreamLoopSandboxBuilder.BuildFromCommandLine</c>.</summary>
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

        // ---------- level ----------

        private static void BuildLevel(Sprite block, Material unlit)
        {
            Transform level = new GameObject("Level").transform;
            void Solid(string name, float x0, float y0, float x1, float y1) => B.Block(level, name, x0, y0, x1, y1, block, unlit);

            Solid("Wall L", -1f, -1f, 0f, TOP);
            Solid("Floor (Ash, Saber)", 0f, -1f, 44f, 0f);
            Solid("Floor (pit, left)", 44f, -3f, PIT_MIN, 0f);
            Solid("Pit bottom (2 u deep)", PIT_MIN, -3f, PIT_MAX, PIT_FLOOR);
            Solid("Floor (pit, right)", PIT_MAX, -3f, 60f, 0f);
            Solid("Floor (courtyard, left of the hole)", 60f, -1f, HOLE_MIN, 0f);
            Solid("Floor (courtyard, right of the hole)", HOLE_MAX, -1f, 80f, 0f);
            Solid("Wall above the shortcut door", DOOR_X - 0.5f, 3f, DOOR_X + 0.5f, TOP);
            Solid("Floor (upper corridor)", 80f, -1f, 104f, 0f);

            Solid("Lower wall L", 55f, LOWER_Y, 56f, -3f);
            Solid("Lower floor (y -12)", 55f, BOTTOM, 113f, LOWER_Y);
            Solid("Step 1 (top -9)", 104f, -10f, 107f, -9f);
            Solid("Step 2 (top -6)", 109f, -7f, 112f, -6f);
            Solid("Step 3 (top -3)", 104f, -4f, 107f, -3f);
            Solid("Lower wall R", 112f, LOWER_Y, 113f, -1f);

            Solid("Floor (dart ledge, Gate)", 108f, -1f, 156f, 0f);
            Solid("Dart ledge (feet y 4)", LEDGE_MIN, LEDGE_Y - 0.5f, LEDGE_MAX, LEDGE_Y);
            Solid("Wall R", 156f, -1f, 157f, TOP);
        }

        private static void SafeGround(Transform room, float x, float y, Sprite block, Material unlit)
        {
            var go = new GameObject($"SafeGround x={x}");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(x, y, 0f);
            go.AddComponent<SafeGround>();
            SpriteRenderer mark = B.Box(go.transform, "Marker (debug)", new Vector2(0f, 0.05f), new Vector2(0.5f, 0.1f),
                block, unlit, 4);
            mark.color = new Color32(0xa4, 0xa3, 0xac, 0xff);
        }

        // ---------- enemies ----------

        private static B.EnemyKit Kit(Type type, string name, AttackDefinition attack, EnemyRhythm rhythm,
            EnemyCombatProfile profile) => new B.EnemyKit(type, name, 0f, 0f, attack, rhythm, profile, true);

        private static RhythmEnemy Enemy(Transform parent, in B.EnemyKit kit, CombatDirector director, Sprite block,
            Material unlit, Vector2 feet)
        {
            RhythmEnemy enemy = B.Enemy(kit, director, block, unlit);
            enemy.transform.SetParent(parent, true);
            enemy.transform.position = new Vector3(feet.x, feet.y, 0f);
            return enemy;
        }

        private static void AddAi(RhythmEnemy enemy, EnemyAiConfig config, float patrolMin, float patrolMax, int facing)
        {
            var ai = enemy.gameObject.AddComponent<EnemyAi>();
            B.SetRef(ai, "enemy", enemy);
            B.SetRef(ai, "config", config);
            var so = new SerializedObject(ai);
            so.FindProperty("patrolMinX").floatValue = patrolMin;
            so.FindProperty("patrolMaxX").floatValue = patrolMax;
            so.FindProperty("startFacing").intValue = facing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Shrines, door, teapot ----------

        private static Shrine Shrine(Transform room, string id, string name, int order, ShrineKind kind, float x,
            Sprite[] sprites, Sprite prompt, Material unlit)
        {
            var go = new GameObject($"Shrine: {name}");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(x, 0f, 0f);
            var shrine = go.AddComponent<Shrine>();
            shrine.Configure(id, name, order, kind);

            SpriteRenderer body = SpriteChild(go.transform, "Body", new Vector2(0f, 1f), sprites[0], unlit, 2);
            SpriteRenderer e = SpriteChild(go.transform, "E prompt (placeholder)", new Vector2(0f, 2.6f), prompt, unlit, 20);
            e.enabled = false;
            B.SetRef(shrine, "body", body);
            B.SetRef(shrine, "unlitSprite", sprites[0]);
            B.SetRef(shrine, "litSprite", sprites[1]);
            B.SetRef(shrine, "prompt", e);
            return shrine;
        }

        private static ShortcutDoor Door(Transform room, DreamLoop loop, PlayerHazardSensor sensor,
            Sightless.Input.InputReader reader, WorldSoundsConfig sounds, AudioCueScheduler scheduler, Sprite[] sprites,
            Material unlit)
        {
            var go = new GameObject("Shortcut door (opens from the right)");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(DOOR_X, 0f, 0f);
            go.AddComponent<BoxCollider2D>();
            var door = go.AddComponent<ShortcutDoor>();
            door.Configure(DOOR_ID, DoorSide.Right);
            SpriteRenderer body = SpriteChild(go.transform, "Body", new Vector2(0f, 1.5f), sprites[0], unlit, 3);
            B.SetRef(door, "loop", loop);
            B.SetRef(door, "sensor", sensor);
            B.SetRef(door, "input", reader);
            B.SetRef(door, "sounds", sounds);
            B.SetRef(door, "scheduler", scheduler);
            B.SetRef(door, "body", body);
            B.SetRef(door, "closedSprite", sprites[0]);
            B.SetRef(door, "openSprite", sprites[1]);
            return door;
        }

        private static Teapot TeapotAt(Transform room, DreamLoop loop, PlayerHealth health, PlayerHazardSensor sensor,
            WorldSoundsConfig sounds, CombatAudioConfig audio, AudioCueScheduler scheduler, Sprite sprite, Material unlit)
        {
            var go = new GameObject("Teapot");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(TEAPOT_X, LOWER_Y, 0f);
            var pot = go.AddComponent<Teapot>();
            pot.Configure(TEAPOT_ID);
            SpriteChild(go.transform, "Body", new Vector2(0f, 0.5f), sprite, unlit, 3);
            var boil = go.AddComponent<AudioSource>();
            boil.playOnAwake = false;
            boil.loop = true;
            boil.spatialBlend = 0f;
            B.SetRef(pot, "boil", boil);
            B.SetRef(pot, "loop", loop);
            B.SetRef(pot, "health", health);
            B.SetRef(pot, "sensor", sensor);
            B.SetRef(pot, "sounds", sounds);
            B.SetRef(pot, "spatial", audio);
            B.SetRef(pot, "scheduler", scheduler);
            return pot;
        }

        private static SpriteRenderer SpriteChild(Transform parent, string name, Vector2 local, Sprite sprite, Material unlit,
            int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = unlit;
            sr.sortingOrder = order;
            return sr;
        }

        // ---------- UI ----------

        /// <summary>A black image over everything, HUD included (canvas order 100).</summary>
        private static ScreenFader BuildFader(PlayerHealth health)
        {
            var go = new GameObject("Screen fade");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            RectTransform black = B.Stretch((RectTransform)go.transform, "Black", 0f);
            Image image = B.UiImage(black, Color.black);
            image.enabled = false;
            var fader = go.AddComponent<ScreenFader>();
            B.SetRef(fader, "health", health);
            B.SetRef(fader, "image", image);
            return fader;
        }

        /// <summary>The teleport menu on the HUD canvas: a Shadow panel in the middle, one line per Shrine.</summary>
        private static void BuildMenu(ShrineInteractor interactor, DreamLoop loop, ShrineTeleporter teleporter,
            PlayerHealth health, Sightless.Input.InputReader reader)
        {
            GameObject hud = GameObject.Find("HUD");
            if (hud == null) throw new InvalidOperationException("HUD canvas not found.");
            const int lineHeight = 14, width = 180, maxLines = 6;
            RectTransform panel = B.UiRect(hud.transform, "Shrine menu", new Vector2((640 - width) / 2, -120),
                new Vector2(width, 22 + lineHeight * 3));
            B.UiImage(panel, HudPalette.Shadow);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text title = B.UiText(B.UiRect(panel, "Title", new Vector2(8, -4), new Vector2(width - 16, lineHeight)), font,
                TextAnchor.MiddleLeft);
            title.text = "Shrines";
            title.color = HudPalette.MistGrey;
            var lines = new Text[maxLines];
            for (int i = 0; i < maxLines; i++)
            {
                lines[i] = B.UiText(B.UiRect(panel, $"Line {i + 1}", new Vector2(8, -4 - lineHeight * (i + 1)),
                    new Vector2(width - 16, lineHeight)), font, TextAnchor.MiddleLeft);
                lines[i].enabled = false;
            }
            var view = hud.AddComponent<ShrineMenuView>();
            B.SetRef(view, "interactor", interactor);
            B.SetRef(view, "loop", loop);
            B.SetRef(view, "teleporter", teleporter);
            B.SetRef(view, "health", health);
            B.SetRef(view, "input", reader);
            B.SetRef(view, "panel", panel.gameObject);
            B.SetRefs(view, "lines", lines.Cast<UnityEngine.Object>().ToArray());
            panel.gameObject.SetActive(false);
        }

        // ---------- assets ----------

        /// <summary>The world sounds asset; a clip left empty is filled with its placeholder.</summary>
        private static WorldSoundsConfig WorldSounds()
        {
            WorldSoundsConfig cfg = B.GetOrCreate<WorldSoundsConfig>(WORLD_SOUNDS_PATH);
            var so = new SerializedObject(cfg);
            void Fill(string field, string clip)
            {
                SerializedProperty p = so.FindProperty(field);
                if (p.objectReferenceValue == null) p.objectReferenceValue = B.LoadClip($"{B.PLACEHOLDER_DIR}/{clip}.wav");
            }
            Fill("shrineTouchClip", "sfx_shrine_touch_ph");
            Fill("shrineRefillClip", "sfx_player_tea_drink_ph");
            Fill("doorOpenClip", "sfx_door_open_ph");
            Fill("doorLockedClip", "sfx_door_locked_ph");
            Fill("teapotBoilClip", "sfx_teapot_boil_ph");
            Fill("teapotPickupClip", "sfx_teapot_pickup_ph");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        /// <summary>The <paramref name="count"/> frames of a prop sheet, in order (prop_x_0, prop_x_1, …).</summary>
        private static Sprite[] Sheet(string path, int count)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
            if (sprites.Length < count) throw new InvalidOperationException($"{path}: {sprites.Length} sprites, expected {count}.");
            return sprites;
        }

        private static T Need<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException($"Missing {path}");
            return asset;
        }
    }
}
