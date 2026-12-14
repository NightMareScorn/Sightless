using System;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Core.Timing;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Input;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the combat test room Sandbox/CombatSandbox (DEV-05, DEV-07): the player with a Saber Bandit at
    /// x = −1.8, a Spearman at +2.5 and a Dart Thrower at −8 (DEV-07 S3b, S5: inside each reach; only the Saber Bandit is on at start, keys
    /// 1/2/3 switch them, 0 respawns all), the combat director, cue scheduler, result sounds, the player's
    /// Strike (and its reach box while it swings, S1), the readout (health and damage windows) and the F1 "eyes closed" blackout. Data assets in Data/Attacks are created only when missing
    /// (tuned values survive) and empty clip slots are filled with the placeholder SFX from
    /// tools/audio/gen_placeholder_sfx.py. DEV-08 adds the player's health and Tea (PlayerHealth, HUD, sounds, keys F5/F6/F7),
    /// the GD-07 camera rig (one CameraRoom per room) and a second room to the right with a pit, spikes, two SafeGround
    /// points and the hazard assist zones. DEV-06 adds the dialogue (runner, box, blips, hints, weapon CALLs, keys F3 / F4 /
    /// F8 / F9 / 4 / 5; the table is imported first) and moves the F1 black under the HUD and the dialogue (Q10).
    /// The scene is rebuilt every time.
    /// Menu: Sightless → Build Combat Sandbox.
    /// </summary>
    public static class CombatSandboxBuilder
    {
        private const string DATA_DIR = "Assets/_Project/Data/Attacks";
        internal const string ATTACK_PATH = DATA_DIR + "/Attack_Saber.asset";
        internal const string RHYTHM_PATH = DATA_DIR + "/Rhythm_SaberBandit.asset";
        internal const string JUDGEMENT_PATH = DATA_DIR + "/CombatJudgementConfig.asset";
        internal const string AUDIO_CONFIG_PATH = DATA_DIR + "/CombatAudioConfig.asset";
        private const string ENEMY_DIR = "Assets/_Project/Data/Enemies";
        internal const string SABER_PROFILE_PATH = ENEMY_DIR + "/Enemy_SaberBandit.asset";
        private const int SABER_HEALTH = 70;
        internal const string SPEAR_ATTACK_PATH = DATA_DIR + "/Attack_Spear.asset";
        internal const string SPEAR_RHYTHM_PATH = DATA_DIR + "/Rhythm_Spearman.asset";
        internal const string SPEAR_PROFILE_PATH = ENEMY_DIR + "/Enemy_Spearman.asset";
        private const int SPEAR_HEALTH = 80;
        private const float SPEAR_TELL2_OFFSET = 0.150f;     // loudest point of sfx_spear_tell2_a/b (DEV-07 spec D)
        internal const string DARTS_ATTACK_PATH = DATA_DIR + "/Attack_Darts.asset";
        internal const string DARTS_RHYTHM_PATH = DATA_DIR + "/Rhythm_DartThrower.asset";
        internal const string DARTS_PROFILE_PATH = ENEMY_DIR + "/Enemy_DartThrower.asset";
        /// <summary>Shared enemy feedback (DEV-26 red flush, DEV-27 Tell glint), created on first build.</summary>
        internal const string FEEDBACK_CONFIG_PATH = ENEMY_DIR + "/EnemyFeedbackConfig.asset";
        /// <summary>DEV-27 placeholder glint (a 9 x 9 px star).</summary>
        internal const string GLINT_SPRITE_PATH = "Assets/_Project/Art/VFX/Combat/vfx_tell_glint.png";
        private const int DARTS_HEALTH = 40;
        private const float DARTS_TELL2_OFFSET = 0.112f;     // loudest point of sfx_darts_tell2, measured (plan Q1)
        private const float TELL_VOLUME_DB = -4f;            // same level as Attack_Saber
        private const float ENEMY_INTERVAL = 4f;
        internal const string STRIKE_CONFIG_PATH = "Assets/_Project/Data/Config/StrikeConfig.asset";
        internal const string HEALTH_CONFIG_PATH = "Assets/_Project/Data/Config/PlayerHealthConfig.asset";
        internal const string PLAYER_SOUNDS_PATH = "Assets/_Project/Data/Config/PlayerSoundsConfig.asset";
        internal const string CAMERA_CONFIG_PATH = "Assets/_Project/Data/Config/CameraConfig.asset";
        internal const int PPU = 32;
        internal const string SFX_DIR = "Assets/_Project/Audio/SFX";
        internal const string PLACEHOLDER_DIR = SFX_DIR + "/_placeholder";
        private const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/CombatSandbox.unity";
        private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Player.prefab";
        internal const string BLOCK_TEXTURE_PATH = "Assets/_Project/Art/Tiles/tile_greybox.png";
        private const string ACTIONS_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        internal const string UNLIT_MATERIAL_PATH = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        internal static readonly Color VOID = new Color32(0x0b, 0x0a, 0x12, 0xff);
        private static readonly Vector2 PLAYER_SPAWN = new Vector2(0f, 0.01f);
        private const float SABER_X = -1.8f;   // inside the Saber's 2 u reach (GDD 5.6, DEV-07 S3b)
        private const float SPEAR_X = 2.5f;    // inside the 3 u thrust and the 4 u pull-through (GDD 5.6)
        private const float DARTS_X = -8f;     // throws from 6-10 u (GDD 5.6)
        private const float SPEAR_PHASE = 2f;  // with all three on, the attacks interleave at first
        private const float DARTS_PHASE = 1.2f;
        internal static readonly Vector2 ENEMY_SIZE = new Vector2(0.8f, 1.8f);

        // DEV-08 rooms, (xMin, yMin, xMax, yMax) in units, walls included. Room 1 is the DEV-07 arena, room 2 the hazards.
        private static readonly Rect ROOM_1 = Rect.MinMaxRect(-13f, -4f, 12f, 9f);
        private static readonly Rect ROOM_2 = Rect.MinMaxRect(12f, -4f, 41f, 9f);
        private static readonly Vector2 ROOM_2_ENTRY = new Vector2(13.5f, 0.01f);
        private const float PIT_X_MIN = 20f;                 // 4 u wide, 3 u deep
        private const float PIT_X_MAX = 24f;
        private const float PIT_FLOOR_Y = -3f;
        private const float SPIKES_X_MIN = 30f;              // 3 u strip on the floor
        private const float SPIKES_X_MAX = 33f;
        private static readonly float[] SAFE_GROUND_X = { 16f, 27f };
        private static readonly Color32 DANGER = new Color32(0xe0, 0x55, 0x4a, 0xff);
        private static readonly Color32 MIST = new Color32(0xa4, 0xa3, 0xac, 0xff);
        /// <summary>Creates missing assets and rebuilds the scene.</summary>
        [MenuItem("Sightless/Build Combat Sandbox")]
        public static void Build()
        {
            // New scene first: NewScene(Single) unloads assets nothing references, which would turn the
            // unmodified data assets loaded below into dead references in batchmode.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AttackDefinition attack = GetOrCreate<AttackDefinition>(ATTACK_PATH);
            FillClips(attack, "tell1Clips", "sfx_saber_tell1_a.wav", "sfx_saber_tell1_b.wav");
            FillTell1ByHits(attack, (2, "sfx_saber_tell1_n2_ph.wav"), (3, "sfx_saber_tell1_n3_ph.wav"));
            FillClips(attack, "tell2Clips", "sfx_saber_tell2_a.wav", "sfx_saber_tell2_b.wav");

            EnemyRhythm rhythm = GetOrCreate<EnemyRhythm>(RHYTHM_PATH);
            CombatJudgementConfig judgement = GetOrCreate<CombatJudgementConfig>(JUDGEMENT_PATH);

            CombatAudioConfig audio = GetOrCreate<CombatAudioConfig>(AUDIO_CONFIG_PATH);
            FillClips(audio, "perfectTransients", "sfx_perfect_transient_a.wav", "sfx_perfect_transient_b.wav",
                "sfx_perfect_transient_c.wav");
            FillClips(audio, "perfectRings", "sfx_perfect_ring_a.wav", "sfx_perfect_ring_b.wav");
            FillClip(audio, "perfectSparks", $"{SFX_DIR}/sfx_perfect_sparks.wav");
            FillClips(audio, "partialClips", "sfx_partial_a.wav", "sfx_partial_b.wav");
            FillClips(audio, "whiffClips", "sfx_whiff_a.wav", "sfx_whiff_b.wav");
            FillClip(audio, "earlyWhiffClip", $"{PLACEHOLDER_DIR}/sfx_sword_whiff_early_ph.wav");
            FillClip(audio, "hitTakenClip", $"{PLACEHOLDER_DIR}/sfx_hit_taken_ph.wav");
            FillClips(audio, "staggerClips", "sfx_stagger_a.wav", "sfx_stagger_b.wav");
            FillClips(audio, "strikeConnectClips", "_placeholder/sfx_strike_connect_ph.wav");
            FillClips(audio, "strikeGuardedClips", "_placeholder/sfx_strike_guarded_ph.wav");

            EnemyCombatProfile saberProfile = GetOrCreateProfile(SABER_PROFILE_PATH, SABER_HEALTH);
            StrikeConfig strikeConfig = GetOrCreate<StrikeConfig>(STRIKE_CONFIG_PATH);
            PlayerHealthConfig healthConfig = GetOrCreate<PlayerHealthConfig>(HEALTH_CONFIG_PATH);
            PlayerSoundsConfig sounds = GetOrCreate<PlayerSoundsConfig>(PLAYER_SOUNDS_PATH);
            FillClip(sounds, "teaDrinkClip", $"{PLACEHOLDER_DIR}/sfx_player_tea_drink_ph.wav");
            FillClip(sounds, "flaskEmptyClip", $"{PLACEHOLDER_DIR}/sfx_player_flask_empty_ph.wav");
            FillClip(sounds, "teaDeniedClip", $"{PLACEHOLDER_DIR}/sfx_player_tea_denied_ph.wav");
            FillClip(sounds, "deathClip", $"{PLACEHOLDER_DIR}/sfx_player_death_ph.wav");
            FillClip(sounds, "heartbeatClip", $"{PLACEHOLDER_DIR}/sfx_hud_heartbeat_ph.wav");
            var cameraConfig = AssetDatabase.LoadAssetAtPath<CameraConfig>(CAMERA_CONFIG_PATH);
            if (cameraConfig == null) throw new InvalidOperationException($"Missing {CAMERA_CONFIG_PATH}; run Sightless → Build Movement Sandbox once.");

            // Spearman (GDD 2.3, 3.2, 5.6; DEV-28): Parry facing it, the shared Parry result sounds; Tell 2 loudest at 150 ms;
            // ±3% pitch.
            AttackDefinition spear = GetOrCreateAttack(SPEAR_ATTACK_PATH, "Spear", CombatResponse.Parry,
                SPEAR_TELL2_OFFSET, 0.03f, requiresFacing: true);
            FillClips(spear, "tell1Clips", "sfx_spear_tell1_a.wav", "sfx_spear_tell1_b.wav");
            FillTell1ByHits(spear, (1, "sfx_spear_tell1_n1_ph.wav"), (2, "sfx_spear_tell1_n2_ph.wav"));
            FillClips(spear, "tell2Clips", "sfx_spear_tell2_a.wav", "sfx_spear_tell2_b.wav");
            EnemyRhythm spearRhythm = GetOrCreateRhythm(SPEAR_RHYTHM_PATH, ENEMY_INTERVAL, 1, 2, 0.6f);
            EnemyCombatProfile spearProfile = GetOrCreateProfile(SPEAR_PROFILE_PATH, SPEAR_HEALTH);

            // Dart Thrower (GDD 2.3, 3.2, 3.5; DEV-28): Parry facing it; no pitch variation (pitch is information).
            AttackDefinition darts = GetOrCreateAttack(DARTS_ATTACK_PATH, "Darts", CombatResponse.Parry,
                DARTS_TELL2_OFFSET, 0f, requiresFacing: true);
            FillClips(darts, "tell1Clips", "sfx_darts_tell1.wav");
            FillTell1ByHits(darts, (2, "sfx_darts_tell1_n2_ph.wav"), (3, "sfx_darts_tell1_n3_ph.wav"));
            FillClips(darts, "tell2Clips", "sfx_darts_tell2.wav");
            FillClips(darts, "perfectResultClips", "sfx_darts_cut_b.wav");
            FillClips(darts, "partialResultClips", "sfx_darts_cut_a.wav");
            EnemyRhythm dartsRhythm = GetOrCreateRhythm(DARTS_RHYTHM_PATH, ENEMY_INTERVAL, 1, 3, 0.6f);
            EnemyCombatProfile dartsProfile = GetOrCreateProfile(DARTS_PROFILE_PATH, DARTS_HEALTH);
            FillClip(dartsProfile, "reflectedDarts.returnClip", $"{SFX_DIR}/sfx_darts_return.wav");

            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UNLIT_MATERIAL_PATH);
            if (unlit == null) throw new InvalidOperationException($"Missing {UNLIT_MATERIAL_PATH}");
            var block = AssetDatabase.LoadAssetAtPath<Sprite>(BLOCK_TEXTURE_PATH);
            if (block == null)
                Debug.LogWarning($"[CombatSandboxBuilder] {BLOCK_TEXTURE_PATH} missing; run Sightless → Build Movement Sandbox once. Blocks will be invisible.");

            var enemies = new[]
            {
                new EnemyKit(typeof(SaberBandit), "Saber Bandit", SABER_X, 0f, attack, rhythm, saberProfile, true),
                new EnemyKit(typeof(Spearman), "Spearman", SPEAR_X, SPEAR_PHASE, spear, spearRhythm, spearProfile, false),
                new EnemyKit(typeof(DartThrower), "Dart Thrower", DARTS_X, DARTS_PHASE, darts, dartsRhythm, dartsProfile, false),
            };
            var vitals = new VitalsKit(healthConfig, sounds, cameraConfig);
            BuildScene(scene, enemies, strikeConfig, judgement, audio, vitals, block, unlit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CombatSandboxBuilder] built {SCENE_PATH}");
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.CombatSandboxBuilder.BuildFromCommandLine</c>.</summary>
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

        /// <summary>The DEV-08 assets.</summary>
        internal readonly struct VitalsKit
        {
            public readonly PlayerHealthConfig Health;
            public readonly PlayerSoundsConfig Sounds;
            public readonly CameraConfig Camera;

            public VitalsKit(PlayerHealthConfig health, PlayerSoundsConfig sounds, CameraConfig camera)
            {
                Health = health;
                Sounds = sounds;
                Camera = camera;
            }
        }

        /// <summary>One enemy of the room.</summary>
        internal readonly struct EnemyKit
        {
            public readonly Type Type;
            public readonly string Name;
            public readonly float X;
            public readonly float Phase;
            public readonly AttackDefinition Attack;
            public readonly EnemyRhythm Rhythm;
            public readonly EnemyCombatProfile Profile;
            public readonly bool OnAtStart;

            public EnemyKit(Type type, string name, float x, float phase, AttackDefinition attack, EnemyRhythm rhythm,
                EnemyCombatProfile profile, bool onAtStart)
            {
                Type = type;
                Name = name;
                X = x;
                Phase = phase;
                Attack = attack;
                Rhythm = rhythm;
                Profile = profile;
                OnAtStart = onAtStart;
            }
        }

        private static void BuildScene(UnityEngine.SceneManagement.Scene scene, EnemyKit[] enemies,
            StrikeConfig strikeConfig, CombatJudgementConfig judgement,
            CombatAudioConfig audio, VitalsKit vitals, Sprite block, Material unlit)
        {
            BuildMainCamera(PLAYER_SPAWN);

            // Room 1 (DEV-07 arena) and room 2 (DEV-08 hazards); floor top at y = 0.
            var level = new GameObject("Level").transform;
            Block(level, "Floor A", -12, -4, PIT_X_MIN, 0, block, unlit);
            Block(level, "Pit floor (4u wide, 3u deep)", PIT_X_MIN, -4, PIT_X_MAX, PIT_FLOOR_Y, block, unlit);
            Block(level, "Floor B", PIT_X_MAX, -4, 40, 0, block, unlit);
            Block(level, "Wall L", -13, -4, -12, 9, block, unlit);
            Block(level, "Wall R", 40, -4, 41, 9, block, unlit);

            CombatCore core = BuildCombatCore(scene, PLAYER_SPAWN, strikeConfig, judgement, audio, block, unlit,
                strikeDebugVisual: true);
            GameObject player = core.Player;
            PlayerMotor motor = core.Motor;
            InputReader reader = core.Reader;
            var binder = core.Binder;
            CombatDirector director = core.Director;
            AudioCueScheduler scheduler = core.Scheduler;
            PlayerCombatInput glue = core.Glue;
            GameObject combatGo = director.gameObject;

            // Enemies (plan Q15), switched by keys 1/2/3; only the first is on at start.
            var keys = combatGo.AddComponent<CombatSandboxKeys>();
            var keyed = new SerializedObject(keys);
            SerializedProperty list = keyed.FindProperty("enemies");
            list.arraySize = enemies.Length;
            var built = new RhythmEnemy[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = built[i] = Enemy(enemies[i], director, block, unlit);
            keyed.ApplyModifiedPropertiesWithoutUndo();

            var readout = combatGo.AddComponent<CombatDebugReadout>();
            SetRef(readout, "combat", director);
            SetRef(readout, "enemyKeys", keys);
            SetRef(readout, "strike", player.GetComponent<PlayerStrike>());

            if (motor != null)
            {
                PlayerHealth health = BuildVitals(player, motor, reader, director, scheduler, glue, binder, built, vitals,
                    block, unlit);
                SetRef(readout, "health", health);
                BuildDialogue(reader, director, health, readout);
            }

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
        }

        /// <summary>The main camera (the only AudioListener), Pixel Perfect 640 × 360, Cinemachine brain (DEV-08, plan Q9).</summary>
        internal static Camera BuildMainCamera(Vector2 at)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(at.x, at.y, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = VOID;
            camGo.AddComponent<AudioListener>();
            var ppc = camGo.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = PPU;
            ppc.refResolutionX = 640;
            ppc.refResolutionY = 360;
            camGo.AddComponent<CinemachineBrain>();
            return cam;
        }

        /// <summary>What <see cref="BuildCombatCore"/> made.</summary>
        internal readonly struct CombatCore
        {
            public readonly GameObject Player;
            public readonly PlayerMotor Motor;
            public readonly InputReader Reader;
            public readonly PlayerMotorInputBinder Binder;
            public readonly CombatDirector Director;
            public readonly AudioCueScheduler Scheduler;
            public readonly PlayerCombatInput Glue;

            public CombatCore(GameObject player, PlayerMotor motor, InputReader reader, PlayerMotorInputBinder binder,
                CombatDirector director, AudioCueScheduler scheduler, PlayerCombatInput glue)
            {
                Player = player;
                Motor = motor;
                Reader = reader;
                Binder = binder;
                Director = director;
                Scheduler = scheduler;
                Glue = glue;
            }
        }

        /// <summary>
        /// The player (prefab), the shared clock and input, the combat director, scheduler, result sounds, the combat input
        /// glue and the player's Strike; with <paramref name="strikeDebugVisual"/> the sandbox reach box too.
        /// </summary>
        internal static CombatCore BuildCombatCore(UnityEngine.SceneManagement.Scene scene, Vector2 spawn,
            StrikeConfig strikeConfig, CombatJudgementConfig judgement, CombatAudioConfig audio, Sprite block, Material unlit,
            bool strikeDebugVisual)
        {
            // Player: the DEV-02 prefab when present (A/D turns to face a side), else a static stand-in.
            GameObject player;
            PlayerMotor motor = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PREFAB_PATH);
            if (prefab != null)
            {
                player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                motor = player.GetComponent<PlayerMotor>();
            }
            else
            {
                Debug.LogWarning("[CombatSandboxBuilder] Player prefab missing; using a static stand-in facing right.");
                player = new GameObject("Player (stand-in)");
                var sr = player.AddComponent<SpriteRenderer>();
                sr.sprite = block;
                sr.sharedMaterial = unlit;
                player.transform.localScale = new Vector3(0.6f, 1.6f, 1f);
            }
            player.transform.position = spawn;

            // One shared clock (DEV-04) for input timestamps, tell scheduling and judgement.
            // Reuse an InputReader on the player if DEV-04 put one there, else add one next to the clock.
            var clockGo = new GameObject("Clock + Input");
            var clock = clockGo.AddComponent<DspGameClock>();
            InputReader reader = player.GetComponentInChildren<InputReader>();
            if (reader == null) reader = clockGo.AddComponent<InputReader>();
            // Loaded as a plain Object so the editor assembly needs no Unity.InputSystem reference.
            UnityEngine.Object actions = AssetDatabase.LoadMainAssetAtPath(ACTIONS_PATH);
            if (actions == null) Debug.LogWarning($"[CombatSandboxBuilder] {ACTIONS_PATH} missing; InputReader has no actions.");
            else SetRef(reader, "actions", actions);
            SetRef(reader, "clock", clock);
            var binder = player.GetComponent<PlayerMotorInputBinder>();
            if (binder != null) SetRef(binder, "reader", reader);

            // Combat systems.
            var combatGo = new GameObject("Combat");
            var scheduler = combatGo.AddComponent<AudioCueScheduler>();
            var director = combatGo.AddComponent<CombatDirector>();
            SetRef(director, "clock", clock);
            SetRef(director, "judgementConfig", judgement);
            SetRef(director, "audioConfig", audio);
            SetRef(director, "scheduler", scheduler);
            SetRef(director, "player", player.transform);

            var feedback = combatGo.AddComponent<CombatFeedbackAudio>();
            SetRef(feedback, "combat", director);

            var glue = combatGo.AddComponent<PlayerCombatInput>();
            SetRef(glue, "input", reader);
            SetRef(glue, "combat", director);
            SetRef(glue, "motor", motor);

            // The player's Strike (DEV-07): combo, Counter, hits enemies; the binder locks walking during it.
            if (motor != null)
            {
                var strike = player.AddComponent<PlayerStrike>();
                SetRef(strike, "input", reader);
                SetRef(strike, "combat", director);
                SetRef(strike, "motor", motor);
                SetRef(strike, "config", strikeConfig);
                if (binder != null) SetRef(binder, "strike", strike);

                // Sandbox-only: the Strike's reach box, bright while Active (S1).
                if (strikeDebugVisual)
                {
                    var visualGo = new GameObject("Strike debug visual");
                    SpriteRenderer reachBox = Box(visualGo.transform, "Reach box", Vector2.zero, Vector2.one, block, unlit, 10);
                    reachBox.enabled = false;
                    var visual = visualGo.AddComponent<StrikeDebugVisual>();
                    SetRef(visual, "strike", strike);
                    SetRef(visual, "motor", motor);
                    SetRef(visual, "config", strikeConfig);
                    SetRef(visual, "box", reachBox);
                }
            }

            return new CombatCore(player, motor, reader, binder, director, scheduler, glue);
        }

        /// <summary>
        /// DEV-08: rooms (camera rooms, SafeGround, pit, spikes, assist zones), the camera rig, PlayerHealth and its sensor,
        /// the player's health sounds, the HUD and the F5/F6/F7 keys; every health reference of the input and Strike.
        /// </summary>
        private static PlayerHealth BuildVitals(GameObject player, PlayerMotor motor, InputReader reader,
            CombatDirector director, AudioCueScheduler scheduler, PlayerCombatInput glue, PlayerMotorInputBinder binder,
            RhythmEnemy[] enemies, VitalsKit vitals, Sprite block, Material unlit)
        {
            var world = new GameObject("World");
            Room room1 = BuildRoom(world.transform, "Room 1 (combat)", ROOM_1, PLAYER_SPAWN, enemies);
            Room room2 = BuildRoom(world.transform, "Room 2 (hazards)", ROOM_2, ROOM_2_ENTRY, Array.Empty<RhythmEnemy>());

            // Pit: the zone fills the bottom of the trench (falling into it is the hit; invulnerability does not save, Q2).
            float pitMid = (PIT_X_MIN + PIT_X_MAX) * 0.5f;
            Hazard(room2.transform, "Pit", HazardKind.Pit, new Vector2(pitMid, PIT_FLOOR_Y + 0.75f),
                new Vector2(PIT_X_MAX - PIT_X_MIN, 1.5f));
            // Spikes: a thin strip on the floor, drawn in Danger (art bible §4).
            float spikesMid = (SPIKES_X_MIN + SPIKES_X_MAX) * 0.5f;
            Hazard(room2.transform, "Spikes", HazardKind.Spikes, new Vector2(spikesMid, 0.25f),
                new Vector2(SPIKES_X_MAX - SPIKES_X_MIN, 0.5f));
            SpriteRenderer spikes = Box(room2.transform, "Spikes (placeholder)", new Vector2(spikesMid - ROOM_2.center.x,
                0.15f - ROOM_2.center.y), new Vector2(SPIKES_X_MAX - SPIKES_X_MIN, 0.3f), block, unlit, 4);
            spikes.color = DANGER;
            // Coyote 0.13 s near both (plan Q14).
            AssistZone(room2.transform, "Assist zone (pit)", new Vector2(pitMid, -0.5f), new Vector2(PIT_X_MAX - PIT_X_MIN + 4f, 3f));
            AssistZone(room2.transform, "Assist zone (spikes)", new Vector2(spikesMid, 0.5f),
                new Vector2(SPIKES_X_MAX - SPIKES_X_MIN + 4f, 3f));
            foreach (float x in SAFE_GROUND_X)
            {
                var safeGo = new GameObject($"SafeGround x={x}");
                safeGo.transform.SetParent(room2.transform, false);
                safeGo.transform.position = new Vector3(x, 0f, 0f);
                safeGo.AddComponent<SafeGround>();
                SpriteRenderer mark = Box(safeGo.transform, "Marker (debug)", new Vector2(0f, 0.05f), new Vector2(0.5f, 0.1f),
                    block, unlit, 4);
                mark.color = MIST;
            }

            var tracker = world.AddComponent<RoomTracker>();
            SetRefs(tracker, "rooms", room1, room2);

            GameCamera gameCamera = BuildCameraRig(motor, vitals.Camera, PLAYER_SPAWN, true, room1, room2);
            PlayerHealth health = BuildHealth(player, motor, reader, director, scheduler, glue, binder, vitals, tracker,
                gameCamera);

            var healthKeys = scheduler.gameObject.AddComponent<HealthSandboxKeys>();
            SetRef(healthKeys, "health", health);

            BuildHud(health);
            return health;
        }

        /// <summary>
        /// PlayerHealth (DEV-08) with its hazard sensor and every health reference of the input and Strike, and the player's
        /// health sounds.
        /// </summary>
        internal static PlayerHealth BuildHealth(GameObject player, PlayerMotor motor, InputReader reader,
            CombatDirector director, AudioCueScheduler scheduler, PlayerCombatInput glue, PlayerMotorInputBinder binder,
            VitalsKit vitals, RoomTracker tracker, GameCamera gameCamera)
        {
            var sensor = player.AddComponent<PlayerHazardSensor>();
            SetRef(sensor, "tracker", tracker);
            SetRef(sensor, "motor", motor);
            SetRef(sensor, "body", player.GetComponent<BoxCollider2D>());

            var health = player.AddComponent<PlayerHealth>();
            SetRef(health, "config", vitals.Health);
            SetRef(health, "combat", director);
            SetRef(health, "input", reader);
            SetRef(health, "motor", motor);
            SetRef(health, "strike", player.GetComponent<PlayerStrike>());
            SetRef(health, "sensor", sensor);
            SetRef(health, "rooms", tracker);
            SetRef(health, "gameCamera", gameCamera);
            SetRef(health, "body", player.GetComponentInChildren<SpriteRenderer>());

            if (binder != null) SetRef(binder, "health", health);
            SetRef(glue, "health", health);
            var strike = player.GetComponent<PlayerStrike>();
            if (strike != null) SetRef(strike, "health", health);

            var vitalsAudio = scheduler.gameObject.AddComponent<PlayerVitalsAudio>();
            SetRef(vitalsAudio, "health", health);
            SetRef(vitalsAudio, "config", vitals.Sounds);
            SetRef(vitalsAudio, "scheduler", scheduler);
            return health;
        }

        internal static Room BuildRoom(Transform parent, string name, Rect bounds, Vector2 entry, RhythmEnemy[] enemies)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = bounds.center;
            var cameraRoom = go.AddComponent<CameraRoom>();
            var so = new SerializedObject(cameraRoom);
            so.FindProperty("size").vector2Value = bounds.size;
            so.ApplyModifiedPropertiesWithoutUndo();

            var entryGo = new GameObject("Entry");
            entryGo.transform.SetParent(go.transform, false);
            entryGo.transform.position = entry;

            var room = go.AddComponent<Room>();
            SetRef(room, "entry", entryGo.transform);
            SetRefs(room, "enemies", enemies);
            return room;
        }

        internal static void Hazard(Transform parent, string name, HazardKind kind, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var zone = go.AddComponent<HazardZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void AssistZone(Transform parent, string name, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var zone = go.AddComponent<HazardAssistZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("size").vector2Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>GD-07 camera as in the movement sandbox: one passive Cinemachine camera moved by GameCamera.</summary>
        internal static GameCamera BuildCameraRig(PlayerMotor motor, CameraConfig config, Vector2 at, bool debugKeys,
            params Room[] rooms)
        {
            var rig = new GameObject("Camera Rig");
            var vcamGo = new GameObject("CM Gameplay");
            vcamGo.transform.SetParent(rig.transform, false);
            vcamGo.transform.position = new Vector3(at.x, at.y, -10f);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            LensSettings lens = vcam.Lens;
            lens.OrthographicSize = config.ViewHeight * 0.5f;
            vcam.Lens = lens;
            vcamGo.AddComponent<CinemachinePixelPerfect>();

            var gameCamera = vcamGo.AddComponent<GameCamera>();
            SetRef(gameCamera, "config", config);
            SetRef(gameCamera, "player", motor);
            var cameraRooms = new CameraRoom[rooms.Length];
            for (int i = 0; i < rooms.Length; i++) cameraRooms[i] = rooms[i].GetComponent<CameraRoom>();
            SetRefs(gameCamera, "rooms", cameraRooms);

            if (debugKeys)
            {
                var keys = rig.AddComponent<CameraDebugKeys>();
                SetRef(keys, "gameCamera", gameCamera);
            }
            return gameCamera;
        }

        /// <summary>
        /// The HUD (GDD 2.6; art bible §7; plan Q11): a Screen Space Overlay canvas laid out in 640 × 360 pixels and scaled
        /// by whole numbers; top-left, 8 px from the edges: the health bar (5 segments) and "Tea × N" under it.
        /// </summary>
        internal static void BuildHud(PlayerHealth health)
        {
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvasGo.AddComponent<PixelCanvasScaler>();

            const int barWidth = 100;
            RectTransform bar = UiRect(canvasGo.transform, "Health bar", new Vector2(8, -8), new Vector2(barWidth + 2, 8));
            UiImage(bar, HudPalette.Shadow);
            RectTransform inner = UiRect(bar, "Inner", new Vector2(1, -1), new Vector2(barWidth, 6));
            RectTransform fill = UiRect(inner, "Fill", Vector2.zero, new Vector2(barWidth, 6));
            Image fillImage = UiImage(fill, HudPalette.Bamboo);
            RectTransform orange = UiRect(inner, "Orange (DEV-24)", new Vector2(barWidth, 0), new Vector2(0, 6));
            Image orangeImage = UiImage(orange, HudPalette.Recovery);
            for (int i = 1; i < 5; i++)
            {
                RectTransform mark = UiRect(inner, $"Mark {i}", new Vector2(HealthBarLayout.MarkX(i, 5, barWidth), 0),
                    new Vector2(1, 6));
                UiImage(mark, HudPalette.Void);
            }
            var barView = bar.gameObject.AddComponent<HealthBarView>();
            SetRef(barView, "health", health);
            SetRef(barView, "fill", fillImage);
            SetRef(barView, "orange", orangeImage);
            var barSo = new SerializedObject(barView);
            barSo.FindProperty("widthPx").intValue = barWidth;
            barSo.ApplyModifiedPropertiesWithoutUndo();

            RectTransform tea = UiRect(canvasGo.transform, "Tea", new Vector2(8, -20), new Vector2(60, 12));
            RectTransform tile = UiRect(tea, "Tile", Vector2.zero, new Vector2(12, 12));
            UiImage(tile, HudPalette.Shadow);
            RectTransform iconRect = UiRect(tile, "Icon", new Vector2(2, -2), new Vector2(8, 8));
            Image icon = UiImage(iconRect, HudPalette.Gold);
            icon.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"); // round placeholder
            RectTransform labelRect = UiRect(tea, "Label", new Vector2(16, 0), new Vector2(44, 12));
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 10;
            label.color = HudPalette.White;
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = TeaCounterView.Label(HUD_TEA_AT_BUILD); // replaced at run time
            var teaView = tea.gameObject.AddComponent<TeaCounterView>();
            SetRef(teaView, "health", health);
            SetRef(teaView, "icon", icon);
            SetRef(teaView, "label", label);
        }

        private const int HUD_TEA_AT_BUILD = 2;

        // DEV-06 dialogue layout, 640 × 360 pixels from the bottom left (plan §5).
        private static readonly Vector2 DIALOGUE_BOX_POS = new Vector2(8, 8);
        private static readonly Vector2 DIALOGUE_BOX_SIZE = new Vector2(624, 64);
        private const int DIALOGUE_SORTING = 10;   // over the HUD (0)
        private const int BLACKOUT_SORTING = -10;  // under the HUD and the dialogue
        private static readonly Vector2 CHOICE_SIZE = new Vector2(150, 14);

        /// <summary>
        /// DEV-06: imports the dialogue table, then builds the "Dialogue" object (runner, blips, hints, weapon CALLs, keys)
        /// and its overlay canvas (box, name, text, CHOICE buttons, CALL line, key icon), and the F1 blackout canvas.
        /// </summary>
        private static void BuildDialogue(InputReader reader, CombatDirector director, PlayerHealth health,
            CombatDebugReadout readout)
        {
            DialogueKit kit = BuildDialogueCore(reader, director, health);
            kit.Callouts.enabled = false; // F8 "Elder mode" switches it on
            var keys = kit.Runner.gameObject.AddComponent<DialogueSandboxKeys>();
            SetRef(keys, "runner", kit.Runner);
            SetRef(keys, "hints", kit.Hints);
            SetRef(keys, "callouts", kit.Callouts);
            SetRef(keys, "combat", director);
            SetRef(readout, "dialogueKeys", keys);

            // F1 "eyes closed": black under the HUD and the dialogue (Q10).
            var blackGo = new GameObject("Eyes closed (F1)");
            var black = blackGo.AddComponent<Canvas>();
            black.renderMode = RenderMode.ScreenSpaceOverlay;
            black.sortingOrder = BLACKOUT_SORTING;
            var blackRect = (RectTransform)blackGo.transform;
            var fill = new GameObject("Black", typeof(RectTransform));
            fill.transform.SetParent(blackRect, false);
            var fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            UiImage(fillRect, Color.black);
            blackGo.SetActive(false);
            SetRef(readout, "blackout", blackGo);
        }

        /// <summary>What <see cref="BuildDialogueCore"/> made.</summary>
        internal readonly struct DialogueKit
        {
            public readonly DialogueRunner Runner;
            public readonly DialogueHints Hints;
            public readonly CombatCallouts Callouts;
            public readonly DialogueView View;
            public readonly Canvas Canvas;

            public DialogueKit(DialogueRunner runner, DialogueHints hints, CombatCallouts callouts, DialogueView view,
                Canvas canvas)
            {
                Runner = runner;
                Hints = hints;
                Callouts = callouts;
                View = view;
                Canvas = canvas;
            }
        }

        /// <summary>
        /// DEV-06: imports the dialogue table, then builds the "Dialogue" object (runner, blips, hints, weapon CALLs) and its
        /// overlay canvas (box, name, text, CHOICE buttons, CALL line, key icon).
        /// </summary>
        internal static DialogueKit BuildDialogueCore(InputReader reader, CombatDirector director, PlayerHealth health)
        {
            DialogueImportResult import = DialogueImporter.Import();
            if (!import.Succeeded)
                throw new InvalidOperationException("Dialogue import failed: " + string.Join("; ", import.Errors));
            var config = AssetDatabase.LoadAssetAtPath<DialogueConfig>(DialogueImporter.CONFIG_PATH);

            var go = new GameObject("Dialogue");
            var blips = go.AddComponent<TextBlipPlayer>();
            SetRef(blips, "config", config);
            var runner = go.AddComponent<DialogueRunner>();
            SetRef(runner, "database", import.Database);
            SetRef(runner, "config", config);
            SetRef(runner, "input", reader);
            SetRef(runner, "health", health);
            SetRef(runner, "blips", blips);
            var hints = go.AddComponent<DialogueHints>();
            SetRef(hints, "runner", runner);
            SetRef(hints, "input", reader);
            SetRef(hints, "combat", director);
            SetRef(hints, "health", health);
            var callouts = go.AddComponent<CombatCallouts>();
            SetRef(callouts, "combat", director);
            SetRef(callouts, "runner", runner);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Canvas over the HUD, same 640 × 360 integer scale.
            var canvasGo = new GameObject("Dialogue UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = DIALOGUE_SORTING;
            canvasGo.AddComponent<PixelCanvasScaler>();

            RectTransform box = UiRectBottom(canvasGo.transform, "Box", DIALOGUE_BOX_POS, DIALOGUE_BOX_SIZE);
            UiImage(box, HudPalette.Shadow);
            Text nameText = UiText(UiRect(box, "Name", new Vector2(6, -3), new Vector2(200, 12)), font, TextAnchor.UpperLeft);
            nameText.text = "Master";
            Text body = UiText(UiRect(box, "Text", new Vector2(6, -17), new Vector2(DIALOGUE_BOX_SIZE.x - 12, 44)), font,
                TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.text = string.Empty;

            var buttons = new RectTransform[2];
            var frames = new Image[2];
            var labels = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                float x = DIALOGUE_BOX_SIZE.x - 8 - (2 - i) * (CHOICE_SIZE.x + 6);
                RectTransform b = UiRectBottom(box, $"Choice {i + 1}", new Vector2(x, 5), CHOICE_SIZE);
                frames[i] = UiImage(b, HudPalette.MistGrey);
                RectTransform inner = UiRect(b, "Fill", new Vector2(1, -1), CHOICE_SIZE - new Vector2(2, 2));
                UiImage(inner, HudPalette.Shadow);
                labels[i] = UiText(UiRect(b, "Label", Vector2.zero, CHOICE_SIZE), font, TextAnchor.MiddleCenter);
                buttons[i] = b;
                b.gameObject.SetActive(false);
            }
            box.gameObject.SetActive(false);

            // CALL: no box, outlined text (Q8: above the box while it is up).
            RectTransform callRoot = UiRectBottom(canvasGo.transform, "Call", new Vector2(14, 50),
                new Vector2(DIALOGUE_BOX_SIZE.x - 12, 14));
            Text callText = UiText(UiRect(callRoot, "Text", Vector2.zero, new Vector2(DIALOGUE_BOX_SIZE.x - 12, 14)), font,
                TextAnchor.MiddleLeft);
            var outline = callText.gameObject.AddComponent<Outline>();
            outline.effectColor = HudPalette.Void;
            outline.effectDistance = new Vector2(1, -1);
            callRoot.gameObject.SetActive(false);

            // Key icon: a key cap (MistGrey frame, Shadow fill) with the binding's label.
            var iconGo = new GameObject("Key icon", typeof(RectTransform));
            iconGo.transform.SetParent(canvasGo.transform, false);
            var icon = (RectTransform)iconGo.transform;
            icon.anchorMin = icon.anchorMax = Vector2.zero;
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(20, 12);
            UiImage(icon, HudPalette.MistGrey);
            RectTransform iconFill = Stretch(icon, "Fill", 1);
            UiImage(iconFill, HudPalette.Shadow);
            Text iconText = UiText(Stretch(icon, "Label", 0), font, TextAnchor.MiddleCenter);
            iconGo.SetActive(false);

            var view = canvasGo.AddComponent<DialogueView>();
            SetRef(view, "runner", runner);
            SetRef(view, "hints", hints);
            SetRef(view, "box", box.gameObject);
            SetRef(view, "nameText", nameText);
            SetRef(view, "bodyText", body);
            SetRef(view, "callRoot", callRoot);
            SetRef(view, "callText", callText);
            SetRefs(view, "choiceButtons", buttons);
            SetRefs(view, "choiceFrames", frames);
            SetRefs(view, "choiceLabels", labels);
            SetRef(view, "icon", icon);
            SetRef(view, "iconText", iconText);
            return new DialogueKit(runner, hints, callouts, view, canvas);
        }

        internal static RectTransform UiRectBottom(Transform parent, string name, Vector2 bottomLeft, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = bottomLeft;
            r.sizeDelta = size;
            return r;
        }

        internal static RectTransform Stretch(RectTransform parent, string name, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
            return r;
        }

        internal static Text UiText(RectTransform r, Font font, TextAnchor alignment)
        {
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = 10;
            t.color = HudPalette.White;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        internal static RectTransform UiRect(Transform parent, string name, Vector2 topLeft, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = topLeft;
            r.sizeDelta = size;
            return r;
        }

        internal static Image UiImage(RectTransform r, Color color)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static void SetRefs(UnityEngine.Object target, string field, params UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static RhythmEnemy Enemy(in EnemyKit kit, CombatDirector director, Sprite block, Material unlit)
        {
            var go = new GameObject(kit.Name);
            go.transform.position = new Vector3(kit.X, 0f, 0f);

            SpriteRenderer sr = Box(go.transform, "Body (placeholder)", new Vector2(0f, ENEMY_SIZE.y * 0.5f), ENEMY_SIZE,
                block, unlit, 5);

            var enemy = (RhythmEnemy)go.AddComponent(kit.Type);
            SetRef(enemy, "attack", kit.Attack);
            SetRef(enemy, "rhythm", kit.Rhythm);
            SetRef(enemy, "profile", kit.Profile);
            SetRef(enemy, "combat", director);
            SetRef(enemy, "body", sr);
            EnemyFeedbackConfig feedback = FeedbackConfig();
            SetRef(enemy, "feedback", feedback);
            TellGlint(enemy, feedback, unlit, sr.sortingOrder);
            var so = new SerializedObject(enemy);
            so.FindProperty("phaseOffsetSeconds").floatValue = kit.Phase;
            so.FindProperty("bodyHalfWidth").floatValue = ENEMY_SIZE.x * 0.5f;
            so.FindProperty("bodyHeight").floatValue = ENEMY_SIZE.y;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (enemy is Spearman)
            {
                // A thin spear on the side it faces (its back is to the player while staggered).
                SpriteRenderer spear = Box(go.transform, "Spear (placeholder)", new Vector2(-0.9f, 1.1f), new Vector2(1.2f, 0.08f),
                    block, unlit, 6);
                SetRef(enemy, "spear", spear.transform);
            }
            else if (enemy is DartThrower)
            {
                SpriteRenderer dart = Box(go.transform, "Reflected darts (placeholder)", new Vector2(0f, 0.9f),
                    new Vector2(0.3f, 0.3f), block, unlit, 7);
                SetRef(enemy, "dartVisual", dart.transform);
            }

            go.SetActive(kit.OnAtStart);
            return enemy;
        }

        /// <summary>The shared enemy feedback config, created on first use with the placeholder glint sprite.</summary>
        private static EnemyFeedbackConfig FeedbackConfig()
        {
            var cfg = GetOrCreate<EnemyFeedbackConfig>(FEEDBACK_CONFIG_PATH);
            if (cfg.GlintSprite != null) return cfg;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GLINT_SPRITE_PATH);
            if (sprite == null) throw new InvalidOperationException($"Missing {GLINT_SPRITE_PATH}");
            SetRef(cfg, "glintSprite", sprite);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        /// <summary>
        /// DEV-27: the Tell glint of an enemy, a hidden child renderer above the body (its sorting order plus the config's
        /// offset), driven by <see cref="EnemyTellGlint"/>.
        /// </summary>
        private static void TellGlint(RhythmEnemy enemy, EnemyFeedbackConfig cfg, Material unlit, int bodyOrder)
        {
            var go = new GameObject("Tell glint");
            go.transform.SetParent(enemy.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = cfg.GlintSprite;
            sr.sharedMaterial = unlit;
            sr.sortingOrder = bodyOrder + cfg.GlintSortingOffset;
            sr.color = cfg.GlintColor;
            sr.enabled = false;
            var glint = enemy.gameObject.AddComponent<EnemyTellGlint>();
            SetRef(glint, "enemy", enemy);
            SetRef(glint, "config", cfg);
            SetRef(glint, "glint", sr);
        }

        internal static SpriteRenderer Box(Transform parent, string name, Vector2 localPosition, Vector2 size, Sprite block,
            Material unlit, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            child.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = block;
            sr.sharedMaterial = unlit;
            sr.sortingOrder = order;
            return sr;
        }

        internal static void Block(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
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

        internal static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Loads an attack, or creates it with these values (later edits in the asset are kept).</summary>
        private static AttackDefinition GetOrCreateAttack(string path, string attackName, CombatResponse response,
            float tell2Offset, float pitchVariation, bool requiresFacing)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AttackDefinition>(path);
            if (existing != null) return existing;
            AttackDefinition attack = GetOrCreate<AttackDefinition>(path);
            var so = new SerializedObject(attack);
            so.FindProperty("attackName").stringValue = attackName;
            so.FindProperty("correctResponse").enumValueIndex = (int)response;
            so.FindProperty("tell2OffsetSeconds").floatValue = tell2Offset;
            so.FindProperty("pitchVariation").floatValue = pitchVariation;
            so.FindProperty("tellVolumeDb").floatValue = TELL_VOLUME_DB;
            so.FindProperty("requiresFacing").boolValue = requiresFacing;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(attack);
            return attack;
        }

        /// <summary>
        /// Loads a rhythm, or creates one repeating every <paramref name="interval"/> s with <paramref name="minHits"/>–
        /// <paramref name="maxHits"/> hits <paramref name="hitGap"/> s apart (DEV-28).
        /// </summary>
        private static EnemyRhythm GetOrCreateRhythm(string path, float interval, int minHits, int maxHits, float hitGap)
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyRhythm>(path);
            if (existing != null) return existing;
            EnemyRhythm rhythm = GetOrCreate<EnemyRhythm>(path);
            var so = new SerializedObject(rhythm);
            so.FindProperty("comboIntervalSeconds").floatValue = interval;
            so.FindProperty("minHits").intValue = minHits;
            so.FindProperty("maxHits").intValue = maxHits;
            so.FindProperty("hitGapSeconds").floatValue = hitGap;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rhythm);
            return rhythm;
        }

        /// <summary>Loads an enemy profile, or creates it with <paramref name="maxHealth"/> (GDD 5.6) and the GDD windows.</summary>
        private static EnemyCombatProfile GetOrCreateProfile(string path, int maxHealth)
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyCombatProfile>(path);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(ENEMY_DIR)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Enemies");
            EnemyCombatProfile profile = GetOrCreate<EnemyCombatProfile>(path);
            var so = new SerializedObject(profile);
            so.FindProperty("maxHealth").intValue = maxHealth;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Assigns a clip only when the slot is empty, so clips chosen by hand are never overwritten.</summary>
        private static void FillClip(UnityEngine.Object target, string field, string path)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            if (prop.objectReferenceValue != null) return;

            AudioClip clip = LoadClip(path);
            if (clip == null) return;
            prop.objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        /// <summary>Fills a list of variants (files in <see cref="SFX_DIR"/>) only when the list is empty.</summary>
        /// <summary>
        /// DEV-28: the Tell 1 per number of hits (placeholders until AUD-04), seeded only when the list is empty.
        /// </summary>
        private static void FillTell1ByHits(AttackDefinition attack, params (int hits, string file)[] entries)
        {
            var so = new SerializedObject(attack);
            SerializedProperty list = so.FindProperty("tell1ByHits");
            if (list.arraySize > 0) return;
            foreach ((int hits, string file) in entries)
            {
                AudioClip clip = LoadClip($"{PLACEHOLDER_DIR}/{file}");
                if (clip == null) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("hits").intValue = hits;
                SerializedProperty clips = e.FindPropertyRelative("clips");
                clips.arraySize = 1;
                clips.GetArrayElementAtIndex(0).objectReferenceValue = clip;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(attack);
        }

        private static void FillClips(UnityEngine.Object target, string field, params string[] fileNames)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(field);
            if (prop.arraySize > 0) return;

            foreach (string fileName in fileNames)
            {
                AudioClip clip = LoadClip($"{SFX_DIR}/{fileName}");
                if (clip == null) continue;
                prop.InsertArrayElementAtIndex(prop.arraySize);
                prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = clip;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        internal static AudioClip LoadClip(string path)
        {
            AssetDatabase.ImportAsset(path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[CombatSandboxBuilder] {path} not found.");
            return clip;
        }

        internal static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
