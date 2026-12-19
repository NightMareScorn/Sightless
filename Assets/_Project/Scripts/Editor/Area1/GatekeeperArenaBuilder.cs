using System;
using System.Collections.Generic;
using System.Linq;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Input;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using static Sightless.EditorTools.WorldSceneKit;
using B = Sightless.EditorTools.CombatSandboxBuilder;
using P = Sightless.EditorTools.Prologue.PrologueBuilder;

namespace Sightless.EditorTools.Area1
{
    /// <summary>
    /// DEV-15, <b>one-off</b>: adds the Gatekeeper arena (room R18) straight into <c>Area1.unity</c> and makes the boss's data
    /// assets. It carves the arena (x 403..422, 18 × 10 tiles inside) out of the stone right of R14, makes the room (boss room,
    /// a camera that stands still), the closing door, the boss with its sprite, Animator, darts and glint, the health bar on the
    /// HUD, the encounter that replaces the temporary <see cref="BossDoor"/> and the R14 reminder line. <see cref="Area1Builder"/>
    /// is not kept in sync (owner decision 16/12): building Area 1 again loses all this. Refuses to run twice.
    /// Menu: Sightless → DEV-15 Add Gatekeeper Arena. Batchmode: <see cref="BuildFromCommandLine"/>.
    /// </summary>
    public static class GatekeeperArenaBuilder
    {
        private const string DATA_DIR = "Assets/_Project/Data/Boss";
        /// <summary>Slash (the base attack), Thrust, Darts and Heavy of the boss.</summary>
        public const string SLASH_PATH = DATA_DIR + "/Attack_Gatekeeper_Slash.asset";
        public const string THRUST_PATH = DATA_DIR + "/Attack_Gatekeeper_Thrust.asset";
        public const string DARTS_PATH = DATA_DIR + "/Attack_Gatekeeper_Darts.asset";
        public const string HEAVY_PATH = DATA_DIR + "/Attack_Gatekeeper_Heavy.asset";
        public const string RHYTHM_PATH = DATA_DIR + "/Rhythm_Gatekeeper.asset";
        public const string PROFILE_PATH = DATA_DIR + "/Enemy_Gatekeeper.asset";
        private const string PRESENCE_PATH = "Assets/_Project/Data/Config/EnemyPresenceConfig.asset";

        // The arena: 20 tiles wide with a wall column at each end, 10 tiles of air above a floor at y = -4.
        private const int WALL_LEFT = 403, WALL_RIGHT = 422, FLOOR_Y = -4, CEILING_Y = 6;
        private const int SIDE_PADDING = 6;
        private const float SKIN = 0.01f;
        private const string ARENA_NAME = "R18 Gatekeeper Arena";

        /// <summary>Builds, asking nothing (it refuses a second run).</summary>
        [MenuItem("Sightless/DEV-15 Add Gatekeeper Arena")]
        public static void BuildFromMenu() => Build();

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.Area1.GatekeeperArenaBuilder.BuildFromCommandLine</c>.</summary>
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

        /// <summary>Makes the assets and edits the scene.</summary>
        public static void Build()
        {
            BuildAssets();
            EditorSceneManager.OpenScene(Area1Builder.SCENE_PATH, OpenSceneMode.Single);
            if (GameObject.Find(ARENA_NAME) != null) throw new InvalidOperationException("The Gatekeeper arena is already in the scene.");

            var unlit = P.Need<Material>(B.UNLIT_MATERIAL_PATH);
            var block = P.Need<Sprite>(B.BLOCK_TEXTURE_PATH);
            Sprite[] doorSprites = Sheet(DOOR_SPRITE_PATH, 2);

            CarveArena();

            var director = Find<CombatDirector>();
            var health = Find<PlayerHealth>();
            var motor = Find<PlayerMotor>();
            var sensor = Find<PlayerHazardSensor>();
            var reader = Find<InputReader>();
            var fader = Find<ScreenFader>();
            var runner = Find<DialogueRunner>();
            var tracker = Find<RoomTracker>();
            var gameCamera = Find<GameCamera>();
            var loop = Find<DreamLoop>();
            Transform world = GameObject.Find("World").transform;

            // The boss.
            Gatekeeper boss = BuildBoss(director, block, unlit);

            // The room: boss room, a camera that holds still on a view-sized rectangle.
            Rect bounds = Rect.MinMaxRect(WALL_LEFT, FLOOR_Y - 1f, WALL_RIGHT + 1, FLOOR_Y - 1f + 11.25f);
            Room room = B.BuildRoom(world, ARENA_NAME, bounds, new Vector2(WALL_LEFT + 3.5f, FLOOR_Y + SKIN),
                new RhythmEnemy[] { boss });
            SetBool(room, "isBossRoom", true);
            boss.transform.SetParent(room.transform, true);
            WorldPrefabBuilder.PlaceNight(room.transform, "Night R18", Rect.MinMaxRect(WALL_LEFT + 1, FLOOR_Y, WALL_RIGHT, CEILING_Y));
            AppendRoom(tracker, room);
            AppendCameraRoom(gameCamera, room.GetComponent<CameraRoom>());

            // The door that shuts behind the Disciple.
            LockDoor door = MakeLockDoor(room.transform, "Arena door (shuts behind the Disciple)",
                new Vector2(WALL_LEFT + 1.5f, FLOOR_Y), doorSprites, unlit);

            // The health bar on the HUD.
            BossHealthBarView bar = BuildBar(boss);

            // The encounter replaces the temporary boss door.
            GatekeeperEncounter encounter = BuildEncounter(boss, door, bar, health, sensor, motor, reader, director, tracker,
                gameCamera, runner, fader);
            AppendResettable(loop, encounter);

            // The Disciple's reminder on entering R14.
            var lineGo = new GameObject("R14 line (B1-01)");
            lineGo.transform.SetParent(world, false);
            var trigger = lineGo.AddComponent<ZoneLineTrigger>();
            B.SetRef(trigger, "sensor", sensor);
            B.SetRef(trigger, "dialogue", runner);
            var tso = new SerializedObject(trigger);
            tso.FindProperty("zone").rectValue = new Rect(397f, FLOOR_Y, 6f, 6f);
            tso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[GatekeeperArenaBuilder] arena R18, the boss, the bar and the encounter are in Area1.unity");
        }

        // ---------- data ----------

        /// <summary>The attack, rhythm and profile assets of the boss (made once, updated afterwards).</summary>
        public static void BuildAssets()
        {
            if (!AssetDatabase.IsValidFolder(DATA_DIR)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Boss");

            // Every hit: Tell 1 → opener 1.1 s, Tell 2 at T − 0.25 s.
            Attack(SLASH_PATH, B.ATTACK_PATH, so =>
            {
                so.FindProperty("attackName").stringValue = "Slash";
                so.FindProperty("leadTimeSeconds").floatValue = (float)GatekeeperTimings.LEAD_SECONDS;
                so.FindProperty("tell2OffsetSeconds").floatValue = (float)GatekeeperTimings.TELL2_SECONDS;
            });
            Attack(THRUST_PATH, B.SPEAR_ATTACK_PATH, so =>
            {
                so.FindProperty("attackName").stringValue = "Thrust";
                so.FindProperty("leadTimeSeconds").floatValue = (float)GatekeeperTimings.LEAD_SECONDS;
                so.FindProperty("tell2OffsetSeconds").floatValue = (float)GatekeeperTimings.TELL2_SECONDS;
            });
            Attack(DARTS_PATH, B.DARTS_ATTACK_PATH, so =>
            {
                so.FindProperty("attackName").stringValue = "Darts";
                so.FindProperty("leadTimeSeconds").floatValue = (float)GatekeeperTimings.LEAD_SECONDS;
                so.FindProperty("tell2OffsetSeconds").floatValue = (float)GatekeeperTimings.TELL2_SECONDS;
                so.FindProperty("maxRangeUnits").floatValue = 8f;
            });
            // Heavy: the Saber's Tell 2 at pitch 0.75 and +3 dB, in its own asset so AUD-06 swaps one clip.
            Attack(HEAVY_PATH, B.ATTACK_PATH, so =>
            {
                so.FindProperty("attackName").stringValue = "Heavy";
                so.FindProperty("correctResponse").enumValueIndex = (int)CombatResponse.Dodge;
                so.FindProperty("leadTimeSeconds").floatValue = (float)GatekeeperTimings.LEAD_SECONDS;
                so.FindProperty("tell2OffsetSeconds").floatValue = (float)GatekeeperTimings.TELL2_SECONDS;
                so.FindProperty("basePitch").floatValue = 0.75f;
                so.FindProperty("pitchVariation").floatValue = 0f;
                so.FindProperty("tellVolumeDb").floatValue += 3f;
                so.FindProperty("damage").intValue = 40;
                so.FindProperty("requiresFacing").boolValue = false;
                so.FindProperty("reachUnits").floatValue = 2.5f;
            });

            if (AssetDatabase.LoadAssetAtPath<EnemyRhythm>(RHYTHM_PATH) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<EnemyRhythm>(), RHYTHM_PATH);

            var profile = AssetDatabase.LoadAssetAtPath<EnemyCombatProfile>(PROFILE_PATH);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<EnemyCombatProfile>();
                AssetDatabase.CreateAsset(profile, PROFILE_PATH);
            }
            string keep = profile.name;
            EditorUtility.CopySerialized(P.Need<EnemyCombatProfile>(B.DARTS_PROFILE_PATH), profile); // the reflected-darts sound
            profile.name = keep;
            var pso = new SerializedObject(profile);
            pso.FindProperty("maxHealth").intValue = 300;
            pso.FindProperty("windows.perfectCutsCombo").boolValue = false;
            pso.FindProperty("windows.midComboStaggerSeconds").floatValue = 0.5f;
            pso.FindProperty("windows.lastHitStaggerSeconds").floatValue = 1.0f;
            pso.FindProperty("windows.openingSeconds").floatValue = 0.6f;
            pso.FindProperty("windows.guardsOutsideWindows").boolValue = true;
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static void Attack(string path, string sourcePath, Action<SerializedObject> tweak)
        {
            var asset = AssetDatabase.LoadAssetAtPath<AttackDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<AttackDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            string keep = asset.name;
            EditorUtility.CopySerialized(P.Need<AttackDefinition>(sourcePath), asset);
            asset.name = keep;
            var so = new SerializedObject(asset);
            tweak(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        // ---------- tiles ----------

        /// <summary>Stone to the right of R14 out to the padding of the new camera, then the arena's air cut out of it.</summary>
        private static void CarveArena()
        {
            Area1Map map = Area1Map.Load();
            Tilemap ground = GameObject.Find("Grid/Ground").GetComponent<Tilemap>();
            var solid = P.Need<TileBase>(CourtyardRuleTileBuilder.ASH_SOLID_PATH);
            var cells = new List<Vector3Int>();
            for (int y = map.MinY; y <= map.MaxY; y++)
            for (int x = map.LastX + SIDE_PADDING + 1; x <= WALL_RIGHT + SIDE_PADDING; x++)
                cells.Add(new Vector3Int(x, y, 0));
            ground.SetTiles(cells.ToArray(), Enumerable.Repeat(solid, cells.Count).ToArray());
            for (int y = FLOOR_Y; y < CEILING_Y; y++)
            for (int x = WALL_LEFT + 1; x < WALL_RIGHT; x++)
                ground.SetTile(new Vector3Int(x, y, 0), null);
            ground.CompressBounds();
        }

        // ---------- boss ----------

        private static Gatekeeper BuildBoss(CombatDirector director, Sprite block, Material unlit)
        {
            var kit = new B.EnemyKit(typeof(Gatekeeper), "The Gatekeeper", 0f, 0f, P.Need<AttackDefinition>(SLASH_PATH),
                P.Need<EnemyRhythm>(RHYTHM_PATH), P.Need<EnemyCombatProfile>(PROFILE_PATH), true);
            var boss = (Gatekeeper)B.Enemy(kit, director, block, unlit);
            boss.transform.position = new Vector3(417f, FLOOR_Y, 0f);

            var so = new SerializedObject(boss);
            so.FindProperty("leadTimeOverrideSeconds").floatValue = (float)GatekeeperTimings.LEAD_SECONDS;
            so.FindProperty("thrust").objectReferenceValue = P.Need<AttackDefinition>(THRUST_PATH);
            so.FindProperty("dartsAttack").objectReferenceValue = P.Need<AttackDefinition>(DARTS_PATH);
            so.FindProperty("heavy").objectReferenceValue = P.Need<AttackDefinition>(HEAVY_PATH);
            so.FindProperty("arenaMinX").floatValue = WALL_LEFT + 1 + 0.5f + 0.3f;
            so.FindProperty("arenaMaxX").floatValue = WALL_RIGHT - 0.5f - 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            DressBoss(boss, unlit);
            P.DressDarts(boss, unlit);
            var presence = boss.gameObject.AddComponent<EnemyPresenceAudio>();
            presence.Configure(boss, P.Need<EnemyPresenceConfig>(PRESENCE_PATH));
            return boss;
        }

        /// <summary>The boss's sprite, Animator, Tell glint height, death body and animation driver (like DressEnemy).</summary>
        private static void DressBoss(Gatekeeper boss, Material unlit)
        {
            NpcAnimatorBuilder.CharacterSpec spec = NpcAnimatorBuilder.GATEKEEPER;
            var so = new SerializedObject(boss);
            var body = so.FindProperty("body").objectReferenceValue as SpriteRenderer;
            if (body == null) throw new InvalidOperationException("The boss has no body.");
            body.name = $"Body ({spec.Prefix})";
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = Vector3.one;
            body.sprite = NpcAnimatorBuilder.FirstSprite(spec);
            body.color = Color.white;
            body.sharedMaterial = unlit;
            Animator animator = P.AddAnimator(body, spec);
            float top = SpriteMeasure.OpaqueTop(body.sprite);
            so.FindProperty("tintBody").boolValue = false;
            so.FindProperty("bodyHalfWidth").floatValue = 0.5f;
            so.FindProperty("bodyHeight").floatValue = Mathf.Max(1.8f, top);
            so.ApplyModifiedPropertiesWithoutUndo();

            var glint = boss.GetComponent<EnemyTellGlint>();
            var gso = new SerializedObject(glint);
            gso.FindProperty("headHeight").floatValue = top;
            gso.ApplyModifiedPropertiesWithoutUndo();

            // The death body stays where the boss fell and holds its last frame (no fade: the encounter fades the screen).
            var deathGo = new GameObject("The Gatekeeper (death)");
            deathGo.transform.SetParent(boss.transform.parent, false);
            deathGo.transform.position = boss.transform.position;
            var deathSprite = deathGo.AddComponent<SpriteRenderer>();
            deathSprite.sprite = body.sprite;
            deathSprite.sharedMaterial = unlit;
            deathSprite.sortingOrder = body.sortingOrder;
            var deathAnimator = deathGo.AddComponent<Animator>();
            deathAnimator.runtimeAnimatorController = animator.runtimeAnimatorController;
            deathGo.SetActive(false);

            var driver = boss.gameObject.AddComponent<GatekeeperAnimationDriver>();
            B.SetRef(driver, "boss", boss);
            B.SetRef(driver, "animator", animator);
            B.SetRef(driver, "sprite", body);
            B.SetRefs(driver, "clips", NpcAnimatorBuilder.Clips(spec));
            B.SetRef(driver, "deathBody", deathAnimator);
        }

        // ---------- door, bar, encounter ----------

        private static LockDoor MakeLockDoor(Transform parent, string name, Vector2 feet, Sprite[] sprites, Material unlit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = feet;
            go.AddComponent<BoxCollider2D>();
            var door = go.AddComponent<LockDoor>();
            B.SetRef(door, "body", SpriteChild(go.transform, "Body", new Vector2(0f, 1.5f), sprites[0], unlit, 3));
            B.SetRef(door, "closedSprite", sprites[0]);
            door.SetClosed(false); // open: an empty way; the encounter shuts it
            return door;
        }

        /// <summary>200 × 4 px at the bottom centre of the 640 × 360 HUD, the name just above it (hidden until the fight).</summary>
        private static BossHealthBarView BuildBar(Gatekeeper boss)
        {
            const int w = BossHealthBarModel.WidthPx, h = BossHealthBarModel.HeightPx;
            Canvas hud = Find<HealthBarView>().GetComponentInParent<Canvas>();
            RectTransform root = UiBox(hud.transform, "Boss health bar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(w, 18f));
            B.UiImage(UiBox(root, "Empty", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-w * 0.5f, 0f),
                new Vector2(w, h)), HudPalette.Shadow);
            RectTransform fill = UiBox(root, "Fill", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-w * 0.5f, 0f),
                new Vector2(w, h));
            B.UiImage(fill, HudPalette.Danger); // the ember red of the palette; the player's low health uses it too
            RectTransform nameRect = UiBox(root, "Name", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, h + 2f),
                new Vector2(w, 12f));
            var label = nameRect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 10;
            label.color = HudPalette.White;
            label.alignment = TextAnchor.LowerCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = "The Gatekeeper";
            root.gameObject.SetActive(false);

            var controller = new GameObject("Boss health bar (controller)");
            controller.transform.SetParent(hud.transform, false);
            var view = controller.AddComponent<BossHealthBarView>();
            B.SetRef(view, "boss", boss);
            B.SetRef(view, "root", root.gameObject);
            B.SetRef(view, "fill", fill);
            return view;
        }

        private static RectTransform UiBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = position;
            r.sizeDelta = size;
            return r;
        }

        private static GatekeeperEncounter BuildEncounter(Gatekeeper boss, LockDoor door, BossHealthBarView bar, PlayerHealth health,
            PlayerHazardSensor sensor, PlayerMotor motor, InputReader reader, CombatDirector director, RoomTracker tracker,
            GameCamera gameCamera, DialogueRunner runner, ScreenFader fader)
        {
            GameObject old = GameObject.Find("Boss door (temporary, DEV-15)");
            if (old == null) throw new InvalidOperationException("The temporary boss door is not in the scene.");
            var oldDoor = old.GetComponent<BossDoor>();
            var oldSo = new SerializedObject(oldDoor);
            var prompt = oldSo.FindProperty("prompt").objectReferenceValue as SpriteRenderer;
            var message = oldSo.FindProperty("message").objectReferenceValue as Text;
            UnityEngine.Object.DestroyImmediate(oldDoor);
            old.name = "Gatekeeper door (E)";

            var enc = old.AddComponent<GatekeeperEncounter>();
            B.SetRef(enc, "health", health);
            B.SetRef(enc, "sensor", sensor);
            B.SetRef(enc, "motor", motor);
            B.SetRef(enc, "input", reader);
            B.SetRef(enc, "combat", director);
            B.SetRef(enc, "rooms", tracker);
            B.SetRef(enc, "gameCamera", gameCamera);
            B.SetRef(enc, "dialogue", runner);
            B.SetRef(enc, "fader", fader);
            B.SetRef(enc, "boss", boss);
            B.SetRef(enc, "arenaDoor", door);
            B.SetRef(enc, "bar", bar);
            B.SetRef(enc, "prompt", prompt);
            B.SetRef(enc, "message", message);
            var eso = new SerializedObject(enc);
            eso.FindProperty("playerFeet").vector2Value = new Vector2(406f, FLOOR_Y + SKIN);
            eso.FindProperty("bossFeet").vector2Value = new Vector2(417f, FLOOR_Y);
            eso.ApplyModifiedPropertiesWithoutUndo();
            return enc;
        }

        // ---------- scene helpers ----------

        private static T Find<T>() where T : UnityEngine.Object
        {
            T found = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (found == null) throw new InvalidOperationException($"Area1.unity has no {typeof(T).Name}.");
            return found;
        }

        private static void SetBool(UnityEngine.Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds the room to the tracker, smallest first (a small room wins where two hold the feet).</summary>
        private static void AppendRoom(RoomTracker tracker, Room room)
        {
            var so = new SerializedObject(tracker);
            SerializedProperty list = so.FindProperty("rooms");
            var all = new List<Room>();
            for (int i = 0; i < list.arraySize; i++) all.Add((Room)list.GetArrayElementAtIndex(i).objectReferenceValue);
            all.Add(room);
            Room[] ordered = all.OrderBy(r => r.Bounds.width * r.Bounds.height).ToArray();
            list.arraySize = ordered.Length;
            for (int i = 0; i < ordered.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = ordered[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AppendCameraRoom(GameCamera camera, CameraRoom room)
        {
            var so = new SerializedObject(camera);
            SerializedProperty list = so.FindProperty("rooms");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = room;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AppendResettable(DreamLoop loop, MonoBehaviour resettable)
        {
            var so = new SerializedObject(loop);
            SerializedProperty list = so.FindProperty("resettables");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = resettable;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
