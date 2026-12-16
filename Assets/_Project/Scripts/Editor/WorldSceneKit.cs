using System;
using System.Linq;
using Sightless.Audio;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.UI;
using Sightless.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using B = Sightless.EditorTools.CombatSandboxBuilder;

namespace Sightless.EditorTools
{
    /// <summary>
    /// The pieces of an area with a dream loop (DEV-14), shared by the Dream Loop Sandbox and Area 1 (LD-02): Shrines, the
    /// shortcut door, the teapot, the enemy AI, the screen fade, the Shrine menu and the world sounds asset.
    /// </summary>
    internal static class WorldSceneKit
    {
        /// <summary>Canvas order of the screen fade: over everything.</summary>
        internal const int FADER_SORTING = 100;
        /// <summary>Sounds of Shrines, doors and the teapot (DEV-14), created on first build.</summary>
        internal const string WORLD_SOUNDS_PATH = "Assets/_Project/Data/Config/WorldSoundsConfig.asset";
        internal const string SHRINE_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_shrine.png";
        internal const string DOOR_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_shortcut_door.png";
        internal const string TEAPOT_SPRITE_PATH = "Assets/_Project/Art/Props/Area1/prop_teapot.png";
        internal const string PROMPT_SPRITE_PATH = "Assets/_Project/Art/UI/_placeholder/ui_prompt_e_ph.png";

        /// <summary>Gives a Saber or a Spearman its AI (DEV-25) with a patrol (world x) and the way it first faces.</summary>
        internal static void AddAi(RhythmEnemy enemy, EnemyAiConfig config, float patrolMin, float patrolMax, int facing)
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

        /// <summary>A Shrine standing at <paramref name="feet"/>; <paramref name="sprites"/> unlit, lit.</summary>
        internal static Shrine Shrine(Transform room, string id, string name, int order, ShrineKind kind, Vector2 feet,
            Sprite[] sprites, Sprite prompt, Material unlit)
        {
            var go = new GameObject($"Shrine: {name}");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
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

        /// <summary>A shortcut door opening from the right, bottom centre at <paramref name="feet"/>; <paramref name="sprites"/> closed, open.</summary>
        internal static ShortcutDoor Door(Transform room, string id, Vector2 feet, DreamLoop loop, PlayerHazardSensor sensor,
            Sightless.Input.InputReader reader, WorldSoundsConfig sounds, AudioCueScheduler scheduler, Sprite[] sprites,
            Material unlit)
        {
            var go = new GameObject("Shortcut door (opens from the right)");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            go.AddComponent<BoxCollider2D>();
            var door = go.AddComponent<ShortcutDoor>();
            door.Configure(id, DoorSide.Right);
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

        /// <summary>A teapot standing at <paramref name="feet"/>.</summary>
        internal static Teapot TeapotAt(Transform room, string id, Vector2 feet, DreamLoop loop, PlayerHealth health, PlayerHazardSensor sensor,
            WorldSoundsConfig sounds, CombatAudioConfig audio, AudioCueScheduler scheduler, Sprite sprite, Material unlit)
        {
            var go = new GameObject("Teapot");
            go.transform.SetParent(room, false);
            go.transform.position = feet;
            var pot = go.AddComponent<Teapot>();
            pot.Configure(id);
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

        /// <summary>A sprite on a child object.</summary>
        internal static SpriteRenderer SpriteChild(Transform parent, string name, Vector2 local, Sprite sprite, Material unlit,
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

        /// <summary>A black image over everything, HUD included (<see cref="FADER_SORTING"/>).</summary>
        internal static ScreenFader BuildFader(PlayerHealth health)
        {
            var go = new GameObject("Screen fade");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = FADER_SORTING;
            RectTransform black = B.Stretch((RectTransform)go.transform, "Black", 0f);
            Image image = B.UiImage(black, Color.black);
            image.enabled = false;
            var fader = go.AddComponent<ScreenFader>();
            B.SetRef(fader, "health", health);
            B.SetRef(fader, "image", image);
            return fader;
        }

        /// <summary>The teleport menu on the HUD canvas: a Shadow panel in the middle, one line per Shrine.</summary>
        internal static void BuildMenu(ShrineInteractor interactor, DreamLoop loop, ShrineTeleporter teleporter,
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
        internal static WorldSoundsConfig WorldSounds()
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
        internal static Sprite[] Sheet(string path, int count)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
            if (sprites.Length < count) throw new InvalidOperationException($"{path}: {sprites.Length} sprites, expected {count}.");
            return sprites;
        }
    }
}
