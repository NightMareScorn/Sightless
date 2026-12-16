using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sightless.Audio;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Enemies;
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
    /// Builds Scenes/Area1 (LD-02) from the text map (<see cref="Area1Map"/>) and the numbers of <see cref="Area1Data"/>:
    /// tiles, the 19 rooms, 20 enemies, the Ash Shrine with the Master and the courtyard gate, three Shrines, the shortcut
    /// door, the teapot, spikes with their SafeGround, the arena lock, the temporary boss door, the vignette, the background
    /// and the dream loop. Puts the scene third in the build list (after the Prologue).
    /// Built <b>once</b>: afterwards the scene is edited by hand with the Tile Palette, and building again loses those
    /// edits, so it asks first. Menu: Sightless → Build Area 1. Batchmode: <see cref="BuildFromCommandLine"/>.
    /// </summary>
    public static class Area1Builder
    {
        /// <summary>The scene.</summary>
        public const string SCENE_PATH = "Assets/_Project/Scenes/Area1.unity";

        /// <summary>Ids the loop remembers things by.</summary>
        internal const string ASH_ID = "ash", COURTYARD_ID = "courtyard", GATE_ID = "gate";
        internal const string DOOR_ID = "door_r4_r11", TEAPOT_ID = "teapot_r7";

        private const string VIGNETTE_SHADER_PATH = "Assets/_Project/Art/Shaders/VisionVignette.shader";
        private const string GROUND = "Ground", ONE_WAY = "OneWay", DECOR = "Decor";
        private const int DECOR_SORTING = 2, VIGNETTE_SORTING = -10;
        private const int SIDE_PADDING = 6;          // columns of stone past the map: the camera sees them
        private const float BACKGROUND_GROUND_Y = -5f;
        private const float ROOM_BLEND_SECONDS = 0.35f; // plan Q1
        private const float SKIN = 0.01f;            // feet start this much above the floor

        /// <summary>Builds the scene, asking first when it already exists.</summary>
        [MenuItem("Sightless/Build Area 1")]
        public static void BuildFromMenu()
        {
            if (File.Exists(SCENE_PATH) && !EditorUtility.DisplayDialog("Build Area 1",
                    "Thao tác này sẽ ghi đè Area1.unity: mọi chỉnh sửa tay trong scene sẽ mất.", "Ghi đè", "Hủy"))
                return;
            Build();
        }

        /// <summary>
        /// Batchmode entry: <c>-executeMethod Sightless.EditorTools.Area1.Area1Builder.BuildFromCommandLine</c>. Refuses to
        /// replace an existing scene unless <c>-overwrite</c> is on the command line.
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

        /// <summary>Builds and saves the scene.</summary>
        public static void Build()
        {
            Area1Map map = Area1Map.Load();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var judgement = P.Need<CombatJudgementConfig>(B.JUDGEMENT_PATH);
            var audio = P.Need<CombatAudioConfig>(B.AUDIO_CONFIG_PATH);
            var strikeConfig = P.Need<StrikeConfig>(B.STRIKE_CONFIG_PATH);
            var vitals = new B.VitalsKit(P.Need<PlayerHealthConfig>(B.HEALTH_CONFIG_PATH),
                P.Need<PlayerSoundsConfig>(B.PLAYER_SOUNDS_PATH), P.Need<CameraConfig>(B.CAMERA_CONFIG_PATH));
            var unlit = P.Need<Material>(B.UNLIT_MATERIAL_PATH);
            var block = P.Need<Sprite>(B.BLOCK_TEXTURE_PATH);
            var prompt = P.Need<Sprite>(PROMPT_SPRITE_PATH);
            var teapotSprite = P.Need<Sprite>(TEAPOT_SPRITE_PATH);
            Sprite[] shrineSprites = Sheet(SHRINE_SPRITE_PATH, 2);
            Sprite[] doorSprites = Sheet(DOOR_SPRITE_PATH, 2);
            WorldSoundsConfig sounds = WorldSounds();
            Vector2 spawn = map.One('W') + new Vector2(0f, SKIN);

            B.BuildMainCamera(spawn);
            BuildTiles(map);
            WorldPrefabBuilder.PlaceBackground(Vector2.zero, BACKGROUND_GROUND_Y);
            BuildCaveNight();
            B.CombatCore core = B.BuildCombatCore(scene, spawn, strikeConfig, judgement, audio, block, unlit,
                strikeDebugVisual: false);
            if (core.Motor == null) throw new InvalidOperationException("Area 1 needs the Player prefab.");

            // Rooms with their enemies and spikes.
            Dictionary<string, List<RhythmEnemy>> enemies = BuildEnemies(map, core.Director, block, unlit);
            var world = new GameObject("World");
            var rooms = new Dictionary<string, Room>();
            foreach (Area1Room r in Area1Data.ROOMS)
            {
                Room room = B.BuildRoom(world.transform, $"{r.Id} {r.Name}", r.Bounds, EntryOf(map, r),
                    enemies.TryGetValue(r.Id, out List<RhythmEnemy> own) ? own.ToArray() : Array.Empty<RhythmEnemy>());
                SetFloat(room.GetComponent<CameraRoom>(), "targetOffsetY", r.CameraOffsetY);
                rooms[r.Id] = room;
            }
            BuildSpikes(map, rooms);

            // Rooms overlap by their walls: the smallest first, so a small room wins when two hold the feet.
            Room[] ordered = rooms.Values.OrderBy(r => r.Bounds.width * r.Bounds.height).ToArray();
            var tracker = world.AddComponent<RoomTracker>();
            B.SetRefs(tracker, "rooms", ordered.Cast<UnityEngine.Object>().ToArray());
            GameCamera gameCamera = B.BuildCameraRig(core.Motor, vitals.Camera, spawn, false, ordered);
            SetFloat(gameCamera, "roomBlendSeconds", ROOM_BLEND_SECONDS);
            PlayerHealth health = B.BuildHealth(core.Player, core.Motor, core.Reader, core.Director, core.Scheduler, core.Glue,
                core.Binder, vitals, tracker, gameCamera);
            var sensor = core.Player.GetComponent<PlayerHazardSensor>();
            B.BuildHud(health);
            BuildVignette();
            B.DialogueKit dialogue = B.BuildDialogueCore(core.Reader, core.Director, health);
            UnityEngine.Object.DestroyImmediate(dialogue.Callouts); // the Elder's weapon calls: the Prologue only

            // The dream loop and the Shrines.
            var loopGo = new GameObject("Dream Loop");
            var loop = loopGo.AddComponent<DreamLoop>();
            Shrine ash = Shrine(rooms["R_Ash"].transform, ASH_ID, "Ash Shrine", 0, ShrineKind.Ash, map.One('A'), shrineSprites,
                prompt, unlit);
            Shrine courtyard = Shrine(rooms["R4"].transform, COURTYARD_ID, "Courtyard Shrine", 1, ShrineKind.Waypoint,
                map.One('C'), shrineSprites, prompt, unlit);
            Shrine rest = Shrine(rooms["R13"].transform, GATE_ID, "Gate Shrine", 2, ShrineKind.Rest, map.One('H'), shrineSprites,
                prompt, unlit);
            B.SetRefs(loop, "shrines", ash, courtyard, rest);
            B.SetRef(loop, "rooms", tracker);
            B.SetRef(loop, "combat", core.Director);
            B.SetRef(loop, "dialogue", dialogue.Runner);
            B.SetRef(health, "dreamLoop", loop);

            var interactor = loopGo.AddComponent<ShrineInteractor>();
            B.SetRef(interactor, "loop", loop);
            B.SetRef(interactor, "health", health);
            B.SetRef(interactor, "sensor", sensor);
            B.SetRef(interactor, "input", core.Reader);
            B.SetRef(interactor, "dialogue", dialogue.Runner);
            B.SetRef(interactor, "sounds", sounds);
            B.SetRef(interactor, "scheduler", core.Scheduler);

            ScreenFader fader = BuildFader(health);
            var teleporter = loopGo.AddComponent<ShrineTeleporter>();
            B.SetRef(teleporter, "health", health);
            B.SetRef(teleporter, "motor", core.Motor);
            B.SetRef(teleporter, "combat", core.Director);
            B.SetRef(teleporter, "rooms", tracker);
            B.SetRef(teleporter, "gameCamera", gameCamera);
            B.SetRef(teleporter, "fader", fader);
            BuildMenu(interactor, loop, teleporter, health, core.Reader);

            // Shortcut, teapot.
            Vector2Int doorCell = map.DoorCells.OrderBy(c => c.y).First();
            ShortcutDoor shortcut = Door(rooms["R4"].transform, DOOR_ID, new Vector2(doorCell.x + 0.5f, doorCell.y), loop, sensor,
                core.Reader, sounds, core.Scheduler, doorSprites, unlit);
            B.SetRef(shortcut, "openSprite", null); // open = an empty way: the open sprite is a 3 px line seen from the side
            TeapotAt(rooms["R7"].transform, TEAPOT_ID, map.One('T'), loop, health, sensor, sounds, audio, core.Scheduler,
                teapotSprite, unlit);

            // Arena.
            ArenaLock arena = BuildArena(rooms["R10"], core.Motor, sounds, core.Scheduler, doorSprites, unlit);
            B.SetRefs(loop, "resettables", arena);

            // Ash Shrine: the Master, the gate, the opening.
            BuildMaster(rooms["R_Ash"].transform, map.One('M'), dialogue.Runner, unlit);
            LockDoor gateDoor = MakeLockDoor(rooms["R_Ash"].transform, "Courtyard gate", map.One('g'), true, doorSprites, unlit);
            var gate = gateDoor.gameObject.AddComponent<CourtyardGate>();
            B.SetRef(gate, "loop", loop);
            B.SetRef(gate, "sounds", sounds);
            B.SetRef(gate, "scheduler", core.Scheduler);
            var intro = new GameObject("Area 1 opening").AddComponent<Area1Intro>();
            B.SetRef(intro, "health", health);
            B.SetRef(intro, "motor", core.Motor);
            B.SetRef(intro, "dialogue", dialogue.Runner);
            B.SetRef(intro, "fader", fader);
            B.SetRef(intro, "gate", gate);

            BuildBossDoor(rooms["R14"].transform, map.One('G'), health, sensor, core.Reader, fader, dialogue.Runner,
                doorSprites[0], prompt, unlit);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AddToBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Area1Builder] built {SCENE_PATH}");
        }

        // ---------- tiles ----------

        private static void BuildTiles(Area1Map map)
        {
            var solid = P.Need<TileBase>(CourtyardRuleTileBuilder.ASH_SOLID_PATH);
            var oneWayTile = P.Need<TileBase>(CourtyardRuleTileBuilder.ONE_WAY_PATH);
            var grid = new GameObject("Grid");
            grid.AddComponent<Grid>().cellSize = Vector3.one;

            var stone = new List<Vector2Int>(map.Ground) { Area1Data.ARENA_LINTEL };
            for (int y = map.MinY; y <= map.MaxY; y++)
            for (int i = 1; i <= SIDE_PADDING; i++)
            {
                stone.Add(new Vector2Int(Area1Map.FIRST_X - i, y));
                stone.Add(new Vector2Int(map.LastX + i, y));
            }
            Tilemap ground = P.Layer(grid.transform, GROUND, 0);
            Fill(ground, stone, solid);
            AddCollider(ground);

            Tilemap oneWay = P.Layer(grid.transform, ONE_WAY, 1);
            Fill(oneWay, map.OneWay, oneWayTile);
            AddCollider(oneWay).usedByEffector = true;
            oneWay.gameObject.AddComponent<PlatformEffector2D>().useOneWay = true;

            Tilemap decor = P.Layer(grid.transform, DECOR, DECOR_SORTING);
            P.PaintColumns(decor, map.Columns);
            PaintRopes(decor, map);
        }

        private static void Fill(Tilemap tilemap, IEnumerable<Vector2Int> cells, TileBase tile)
        {
            Vector3Int[] at = cells.Select(c => new Vector3Int(c.x, c.y, 0)).ToArray();
            tilemap.SetTiles(at, Enumerable.Repeat(tile, at.Length).ToArray());
        }

        /// <summary>One merged static collider, as in the Prologue.</summary>
        private static CompositeCollider2D AddCollider(Tilemap tilemap)
        {
            tilemap.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            tilemap.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var composite = tilemap.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            return composite;
        }

        private static void PaintRopes(Tilemap decor, Area1Map map)
        {
            var hook = P.Need<TileBase>(CourtyardRuleTileBuilder.ROPE_HOOK_PATH);
            var rope = P.Need<TileBase>(CourtyardRuleTileBuilder.ROPE_PATH);
            var knot = P.Need<TileBase>(CourtyardRuleTileBuilder.ROPE_KNOT_PATH);
            foreach (KeyValuePair<Vector2Int, Area1RopePiece> c in Area1Ropes.Plan(map))
                decor.SetTile(new Vector3Int(c.Key.x, c.Key.y, 0),
                    c.Value == Area1RopePiece.Hook ? hook : c.Value == Area1RopePiece.Knot ? knot : rope);
        }

        /// <summary>No sky in the rooms under the ground (<see cref="Area1Data.CAVE_ROOMS"/>).</summary>
        private static void BuildCaveNight()
        {
            Transform root = new GameObject("Cave night").transform;
            foreach (Area1Room r in Area1Data.ROOMS)
                if (Area1Data.CAVE_ROOMS.Contains(r.Id)) WorldPrefabBuilder.PlaceNight(root, $"Night {r.Id}", r.Bounds);
        }

        // ---------- enemies, spikes ----------

        private static Dictionary<string, List<RhythmEnemy>> BuildEnemies(Area1Map map, CombatDirector director, Sprite block,
            Material unlit)
        {
            EnemyAiConfig ai = B.GetOrCreate<EnemyAiConfig>(AiSandboxBuilder.AI_CONFIG_PATH);
            var parent = new GameObject("Enemies").transform;
            var result = new Dictionary<string, List<RhythmEnemy>>();
            foreach (Area1Marker m in map.Markers)
            {
                if (!TryKit(m, out string room, out B.EnemyKit kit)) continue;
                RhythmEnemy enemy = B.Enemy(kit, director, block, unlit);
                enemy.transform.SetParent(parent, true);
                enemy.transform.position = m.Feet;
                P.DressEnemy(enemy, parent, unlit);
                SetFloat(enemy, "leadTimeOverrideSeconds", Area1Data.LeadOf(room));
                if (enemy is DartThrower)
                {
                    P.DressDarts(enemy, unlit);
                    enemy.gameObject.AddComponent<LineOfSightGate>();
                }
                else
                {
                    Vector2 patrol = Area1Data.PatrolOf(m);
                    AddAi(enemy, ai, patrol.x, patrol.y, -1);
                }
                if (!result.TryGetValue(room, out List<RhythmEnemy> list)) result[room] = list = new List<RhythmEnemy>();
                list.Add(enemy);
            }
            return result;
        }

        /// <summary>The kit of an enemy marker. The name is unique: it seeds the enemy's hit counts.</summary>
        private static bool TryKit(Area1Marker m, out string room, out B.EnemyKit kit)
        {
            room = null;
            kit = default;
            if (m.Letter != 's' && m.Letter != 'p' && m.Letter != 'd') return false;
            room = Area1Data.RoomAt(m.Column, m.Row).Id;
            string Name(string kind) => $"{kind} {Area1Data.RoomAt(m.Column, m.Row).Id} x{m.Column}";
            kit = m.Letter switch
            {
                's' => new B.EnemyKit(typeof(SaberBandit), Name("Saber Bandit"), 0f, 0f,
                    P.Need<AttackDefinition>(B.ATTACK_PATH), P.Need<EnemyRhythm>(B.RHYTHM_PATH),
                    P.Need<EnemyCombatProfile>(B.SABER_PROFILE_PATH), true),
                'p' => new B.EnemyKit(typeof(Spearman), Name("Spearman"), 0f, 0f,
                    P.Need<AttackDefinition>(B.SPEAR_ATTACK_PATH), P.Need<EnemyRhythm>(B.SPEAR_RHYTHM_PATH),
                    P.Need<EnemyCombatProfile>(B.SPEAR_PROFILE_PATH), true),
                _ => new B.EnemyKit(typeof(DartThrower), Name("Dart Thrower"), 0f, 0f,
                    P.Need<AttackDefinition>(B.DARTS_ATTACK_PATH), P.Need<EnemyRhythm>(B.DARTS_RHYTHM_PATH),
                    P.Need<EnemyCombatProfile>(B.DARTS_PROFILE_PATH), true),
            };
            return true;
        }

        private static void BuildSpikes(Area1Map map, IReadOnlyDictionary<string, Room> rooms)
        {
            foreach (Area1Run run in Area1Map.Runs(map.Spikes))
            {
                Transform room = rooms[Area1Data.RoomAt(run.XMin, run.Y).Id].transform;
                WorldPrefabBuilder.PlaceSpikes(room, run.BottomCentre, run.Length);
                Area1SpikeSite site = Area1SpikeSite.Of(map, run);
                B.AssistZone(room, $"Assist zone (spikes x{run.XMin})", site.Assist.center, site.Assist.size);
                foreach (Vector2 p in site.SafePoints) SafeGround(room, p);
            }
        }

        /// <summary>A SafeGround point, once where two spike runs share a bank.</summary>
        private static void SafeGround(Transform room, Vector2 feet)
        {
            foreach (SafeGround s in room.GetComponentsInChildren<SafeGround>())
                if ((s.Point - feet).sqrMagnitude < 0.01f) return;
            var go = new GameObject($"SafeGround x{feet.x:0.#}");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            go.AddComponent<SafeGround>();
        }

        /// <summary>Where a room is entered: its first place to stand from the left (used only without a dream loop).</summary>
        private static Vector2 EntryOf(Area1Map map, Area1Room r)
        {
            for (int x = r.XMin; x <= r.XMax; x++)
            for (int y = r.YMin; y <= r.YMax; y++)
                if (map.CanStand(x, y)) return new Vector2(x + 0.5f, y + SKIN);
            throw new InvalidOperationException($"{r.Id}: nowhere to stand.");
        }

        // ---------- arena, Ash Shrine, boss door ----------

        private static LockDoor MakeLockDoor(Transform room, string name, Vector2 feet, bool closed, Sprite[] sprites,
            Material unlit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            go.AddComponent<BoxCollider2D>();
            var door = go.AddComponent<LockDoor>();
            B.SetRef(door, "body", SpriteChild(go.transform, "Body", new Vector2(0f, 1.5f), sprites[0], unlit, 3));
            B.SetRef(door, "closedSprite", sprites[0]);
            door.SetClosed(closed); // no open sprite: an open door is an empty way
            return door;
        }

        private static ArenaLock BuildArena(Room room, PlayerMotor motor, WorldSoundsConfig sounds, AudioCueScheduler scheduler,
            Sprite[] sprites, Material unlit)
        {
            Vector2Int l = Area1Data.ARENA_LEFT_DOOR, r = Area1Data.ARENA_RIGHT_DOOR;
            LockDoor left = MakeLockDoor(room.transform, "Arena door, left", new Vector2(l.x + 0.5f, l.y), false, sprites, unlit);
            LockDoor right = MakeLockDoor(room.transform, "Arena door, right", new Vector2(r.x + 0.5f, r.y), false, sprites, unlit);
            var go = new GameObject("Arena lock");
            go.transform.SetParent(room.transform, false);
            var arena = go.AddComponent<ArenaLock>();
            B.SetRef(arena, "room", room);
            B.SetRef(arena, "player", motor);
            B.SetRefs(arena, "doors", left, right);
            B.SetRef(arena, "sounds", sounds);
            B.SetRef(arena, "scheduler", scheduler);
            Area1Room data = Area1Data.ROOMS.Single(x => x.Id == "R10");
            var so = new SerializedObject(arena);
            so.FindProperty("arena").rectValue = Rect.MinMaxRect(data.XMin, data.YMin, data.XMax + 1, data.YMax + 1);
            so.ApplyModifiedPropertiesWithoutUndo();
            return arena;
        }

        private static void BuildMaster(Transform room, Vector2 feet, DialogueRunner runner, Material unlit)
        {
            NpcAnimatorBuilder.CharacterSpec spec = NpcAnimatorBuilder.MASTER;
            var go = new GameObject("Master");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            SpriteRenderer body = SpriteChild(go.transform, "Body (chr_master)", Vector2.zero,
                NpcAnimatorBuilder.FirstSprite(spec), unlit, 5);
            body.flipX = true; // drawn facing right; the Disciple wakes on their left
            var driver = go.AddComponent<NpcTalkDriver>();
            B.SetRef(driver, "runner", runner);
            B.SetRef(driver, "animator", P.AddAnimator(body, spec));
            B.SetRefs(driver, "clips", NpcAnimatorBuilder.Clips(spec));
        }

        private static void BuildBossDoor(Transform room, Vector2 feet, PlayerHealth health, PlayerHazardSensor sensor,
            Sightless.Input.InputReader reader, ScreenFader fader, DialogueRunner runner, Sprite frame, Sprite prompt,
            Material unlit)
        {
            var go = new GameObject("Boss door (temporary, DEV-15)");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            SpriteChild(go.transform, "Frame", new Vector2(0f, 1.5f), frame, unlit, 3);
            SpriteRenderer e = SpriteChild(go.transform, "E prompt (placeholder)", new Vector2(0f, 3.4f), prompt, unlit, 20);
            e.enabled = false;

            var canvasGo = new GameObject("Boss door message");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = FADER_SORTING + 1;
            canvasGo.AddComponent<PixelCanvasScaler>();
            Text text = B.UiText(B.Stretch((RectTransform)canvasGo.transform, "Text (temporary, not dialogue)", 32f),
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), TextAnchor.MiddleCenter);
            text.color = HudPalette.MistGrey;
            text.enabled = false;

            var door = go.AddComponent<BossDoor>();
            B.SetRef(door, "health", health);
            B.SetRef(door, "sensor", sensor);
            B.SetRef(door, "input", reader);
            B.SetRef(door, "fader", fader);
            B.SetRef(door, "dialogue", runner);
            B.SetRef(door, "prompt", e);
            B.SetRef(door, "message", text);
        }

        /// <summary>The narrow sight, under every other canvas.</summary>
        private static void BuildVignette()
        {
            var go = new GameObject("Vision vignette");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = VIGNETTE_SORTING;
            RectTransform image = B.Stretch((RectTransform)go.transform, "Gradient", 0f);
            image.gameObject.AddComponent<RawImage>().raycastTarget = false;
            B.SetRef(image.gameObject.AddComponent<VisionVignette>(), "shader", P.Need<Shader>(VIGNETTE_SHADER_PATH));
        }

        // ---------- helpers ----------

        private static void SetFloat(UnityEngine.Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Bootstrap 0, the Prologue 1, Area 1 at 2, then the others.</summary>
        private static void AddToBuildList()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != SCENE_PATH).ToList();
            int prologue = scenes.FindIndex(s => s.path == P.SCENE_PATH);
            if (prologue < 0) throw new InvalidOperationException("The Prologue is not in the build list.");
            scenes.Insert(prologue + 1, new EditorBuildSettingsScene(SCENE_PATH, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
