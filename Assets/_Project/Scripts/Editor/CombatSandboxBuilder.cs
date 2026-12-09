using System;
using Sightless.Audio;
using Sightless.Combat;
using Sightless.Core.Timing;
using Sightless.Enemies;
using Sightless.Input;
using Sightless.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Builds the combat test room Sandbox/CombatSandbox (DEV-05, DEV-07): the player with a Saber Bandit at
    /// x = −1.8, a Spearman at +2.5 and a Dart Thrower at −8 (DEV-07 S3b, S5: inside each reach; only the Saber Bandit is on at start, keys
    /// 1/2/3 switch them, 0 respawns all), the combat director, cue scheduler, result sounds, the player's
    /// Strike (and its reach box while it swings, S1), the readout (health and damage windows) and the F1 "eyes closed" blackout. Data assets in Data/Attacks are created only when missing
    /// (tuned values survive) and empty clip slots are filled with the placeholder SFX from
    /// tools/audio/gen_placeholder_sfx.py. The scene is rebuilt every time.
    /// Menu: Sightless → Build Combat Sandbox.
    /// </summary>
    public static class CombatSandboxBuilder
    {
        private const string DATA_DIR = "Assets/_Project/Data/Attacks";
        private const string ATTACK_PATH = DATA_DIR + "/Attack_Saber.asset";
        private const string RHYTHM_PATH = DATA_DIR + "/Rhythm_SaberBandit.asset";
        private const string JUDGEMENT_PATH = DATA_DIR + "/CombatJudgementConfig.asset";
        private const string AUDIO_CONFIG_PATH = DATA_DIR + "/CombatAudioConfig.asset";
        private const string ENEMY_DIR = "Assets/_Project/Data/Enemies";
        private const string SABER_PROFILE_PATH = ENEMY_DIR + "/Enemy_SaberBandit.asset";
        private const int SABER_HEALTH = 40;
        private const string SPEAR_ATTACK_PATH = DATA_DIR + "/Attack_Spear.asset";
        private const string SPEAR_RHYTHM_PATH = DATA_DIR + "/Rhythm_Spearman.asset";
        private const string SPEAR_PROFILE_PATH = ENEMY_DIR + "/Enemy_Spearman.asset";
        private const int SPEAR_HEALTH = 50;
        private const float SPEAR_TELL2_OFFSET = 0.150f;     // loudest point of sfx_spear_tell2_a/b (DEV-07 spec D)
        private const string DARTS_ATTACK_PATH = DATA_DIR + "/Attack_Darts.asset";
        private const string DARTS_RHYTHM_PATH = DATA_DIR + "/Rhythm_DartThrower.asset";
        private const string DARTS_PROFILE_PATH = ENEMY_DIR + "/Enemy_DartThrower.asset";
        private const int DARTS_HEALTH = 25;
        private const float DARTS_TELL2_OFFSET = 0.112f;     // loudest point of sfx_darts_tell2, measured (plan Q1)
        private const float TELL_VOLUME_DB = -4f;            // same level as Attack_Saber
        private const float ENEMY_INTERVAL = 4f;
        private const string STRIKE_CONFIG_PATH = "Assets/_Project/Data/Config/StrikeConfig.asset";
        private const string SFX_DIR = "Assets/_Project/Audio/SFX";
        private const string PLACEHOLDER_DIR = SFX_DIR + "/_placeholder";
        private const string SCENE_PATH = "Assets/_Project/Scenes/Sandbox/CombatSandbox.unity";
        private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Player.prefab";
        private const string BLOCK_TEXTURE_PATH = "Assets/_Project/Art/Tiles/tile_greybox.png";
        private const string ACTIONS_PATH = "Assets/_Project/Input/SightlessControls.inputactions";
        private const string UNLIT_MATERIAL_PATH = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        private static readonly Color VOID = new Color32(0x0b, 0x0a, 0x12, 0xff);
        private static readonly Vector2 PLAYER_SPAWN = new Vector2(0f, 0.01f);
        private const float SABER_X = -1.8f;   // inside the Saber's 2 u reach (GDD 5.6, DEV-07 S3b)
        private const float SPEAR_X = 2.5f;    // inside the 3 u thrust and the 4 u pull-through (GDD 5.6)
        private const float DARTS_X = -8f;     // throws from 6-10 u (GDD 5.6)
        private const float SPEAR_PHASE = 2f;  // with all three on, the attacks interleave at first
        private const float DARTS_PHASE = 1.2f;
        private static readonly Vector2 ENEMY_SIZE = new Vector2(0.8f, 1.8f);

        /// <summary>Creates missing assets and rebuilds the scene.</summary>
        [MenuItem("Sightless/Build Combat Sandbox")]
        public static void Build()
        {
            // New scene first: NewScene(Single) unloads assets nothing references, which would turn the
            // unmodified data assets loaded below into dead references in batchmode.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AttackDefinition attack = GetOrCreate<AttackDefinition>(ATTACK_PATH);
            FillClips(attack, "tell1Clips", "sfx_saber_tell1_a.wav", "sfx_saber_tell1_b.wav");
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

            // Spearman (GDD 2.3, 3.2, 5.6): Dodge, facing either way; Tell 2 loudest at 150 ms; ±3% pitch.
            AttackDefinition spear = GetOrCreateAttack(SPEAR_ATTACK_PATH, "Spear", CombatResponse.Dodge,
                SPEAR_TELL2_OFFSET, 0.03f, requiresFacing: false);
            FillClips(spear, "tell1Clips", "sfx_spear_tell1_a.wav", "sfx_spear_tell1_b.wav");
            FillClips(spear, "tell2Clips", "sfx_spear_tell2_a.wav", "sfx_spear_tell2_b.wav");
            FillClips(spear, "perfectResultClips", "sfx_dodge_spear.wav");
            FillClips(spear, "partialResultClips", "sfx_dodge_spear.wav");
            EnemyRhythm spearRhythm = GetOrCreateRhythm(SPEAR_RHYTHM_PATH, ENEMY_INTERVAL);
            EnemyCombatProfile spearProfile = GetOrCreateProfile(SPEAR_PROFILE_PATH, SPEAR_HEALTH);

            // Dart Thrower (GDD 2.3, 3.2, 3.5): Strike facing it; no pitch variation (pitch is information).
            AttackDefinition darts = GetOrCreateAttack(DARTS_ATTACK_PATH, "Darts", CombatResponse.Strike,
                DARTS_TELL2_OFFSET, 0f, requiresFacing: true);
            FillClips(darts, "tell1Clips", "sfx_darts_tell1.wav");
            FillClips(darts, "tell2Clips", "sfx_darts_tell2.wav");
            FillClips(darts, "perfectResultClips", "sfx_darts_cut_b.wav");
            FillClips(darts, "partialResultClips", "sfx_darts_cut_a.wav");
            EnemyRhythm dartsRhythm = GetOrCreateRhythm(DARTS_RHYTHM_PATH, ENEMY_INTERVAL);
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
            BuildScene(scene, enemies, strikeConfig, judgement, audio, block, unlit);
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

        /// <summary>One enemy of the room.</summary>
        private readonly struct EnemyKit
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
            CombatAudioConfig audio, Sprite block, Material unlit)
        {
            // Camera + the only AudioListener.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 2f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = VOID;
            camGo.AddComponent<AudioListener>();

            // Floor and walls (floor top at y = 0).
            var level = new GameObject("Level").transform;
            Block(level, "Floor", -12, -2, 12, 0, block, unlit);
            Block(level, "Wall L", -13, -2, -12, 8, block, unlit);
            Block(level, "Wall R", 12, -2, 13, 8, block, unlit);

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
            player.transform.position = PLAYER_SPAWN;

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
                var visualGo = new GameObject("Strike debug visual");
                SpriteRenderer reachBox = Box(visualGo.transform, "Reach box", Vector2.zero, Vector2.one, block, unlit, 10);
                reachBox.enabled = false;
                var visual = visualGo.AddComponent<StrikeDebugVisual>();
                SetRef(visual, "strike", strike);
                SetRef(visual, "motor", motor);
                SetRef(visual, "config", strikeConfig);
                SetRef(visual, "box", reachBox);
            }

            // Enemies (plan Q15), switched by keys 1/2/3; only the first is on at start.
            var keys = combatGo.AddComponent<CombatSandboxKeys>();
            var keyed = new SerializedObject(keys);
            SerializedProperty list = keyed.FindProperty("enemies");
            list.arraySize = enemies.Length;
            for (int i = 0; i < enemies.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = Enemy(enemies[i], director, block, unlit);
            keyed.ApplyModifiedPropertiesWithoutUndo();

            var readout = combatGo.AddComponent<CombatDebugReadout>();
            SetRef(readout, "combat", director);
            SetRef(readout, "enemyKeys", keys);
            SetRef(readout, "strike", player.GetComponent<PlayerStrike>());

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
        }

        private static RhythmEnemy Enemy(in EnemyKit kit, CombatDirector director, Sprite block, Material unlit)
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

        private static SpriteRenderer Box(Transform parent, string name, Vector2 localPosition, Vector2 size, Sprite block,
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

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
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

        /// <summary>Loads a rhythm, or creates a single-attack rhythm repeating every <paramref name="interval"/> s.</summary>
        private static EnemyRhythm GetOrCreateRhythm(string path, float interval)
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyRhythm>(path);
            if (existing != null) return existing;
            EnemyRhythm rhythm = GetOrCreate<EnemyRhythm>(path);
            var so = new SerializedObject(rhythm);
            so.FindProperty("comboIntervalSeconds").floatValue = interval;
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

        private static AudioClip LoadClip(string path)
        {
            AssetDatabase.ImportAsset(path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[CombatSandboxBuilder] {path} not found.");
            return clip;
        }

        private static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
