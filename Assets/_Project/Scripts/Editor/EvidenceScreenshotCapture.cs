using System.IO;
using System.Reflection;
using Sightless.Dialogue;
using Sightless.Input;
using Sightless.Player;
using Sightless.Prologue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Sightless.World;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Renders still evidence images of the sandboxes into production/qa/evidence/ (coding
    /// standards: retained screenshot for visual work). Renders from a temporary camera in edit
    /// mode, so it shows layout and art, not gameplay feel; the play test is still manual.
    /// Must run with a graphics device (batchmode without -nographics, or from the menu).
    /// </summary>
    public static class EvidenceScreenshotCapture
    {
        private const string MOVEMENT_SCENE = "Assets/_Project/Scenes/Sandbox/MovementSandbox.unity";
        private const string COMBAT_SCENE = "Assets/_Project/Scenes/Sandbox/CombatSandbox.unity";
        private const string PROLOGUE_SCENE = "Assets/_Project/Scenes/Prologue.unity";
        private const float GATE_VIEW_X = 162f; // the gate in view, the room's right edge (172) at the frame's edge
        private const string SOLID_TILE = "Assets/_Project/Art/Tiles/tile_greybox_solid.asset";
        private const string ONEWAY_TILE = "Assets/_Project/Art/Tiles/tile_greybox_oneway.asset";
        private const int WIDTH = 1280;
        private const int HEIGHT = 720;
        private static readonly Color VOID = new Color32(0x0d, 0x0c, 0x14, 0xff);

        /// <summary>Menu entry: renders every evidence image.</summary>
        [MenuItem("Sightless/Capture Evidence Screenshots")]
        public static void CaptureAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene(MOVEMENT_SCENE, OpenSceneMode.Single);
            Render("dev-02-player-closeup.png", new Vector2(6f, 3f), 5.625f);
            Render("dev-02-movement-room.png", new Vector2(23.5f, 5.5f), 14.5f);
            Render("dev-03-movement-room.png", new Vector2(72f, 4.5f), 13f);

            EditorSceneManager.OpenScene(COMBAT_SCENE, OpenSceneMode.Single);
            Render("dev-05-combat-sandbox.png", new Vector2(0f, 2f), 5.625f);

            BuildGreyboxRoom();
            Render("art-04-greybox-ruletile.png", new Vector2(10f, 5f), 6.5f);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>Batchmode entry: <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureFromCommandLine</c>.</summary>
        public static void CaptureFromCommandLine() => CaptureAll();

        /// <summary>
        /// DEV-07 layout image: the combat sandbox with all three enemies switched on (in memory only; the scene
        /// is not saved, so in play only the Saber Bandit is on at start). Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureCombatEnemiesFromCommandLine</c>.
        /// </summary>
        public static void CaptureCombatEnemiesFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(COMBAT_SCENE, OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.GetComponent<Sightless.Enemies.RhythmEnemy>() != null) root.SetActive(true);
                Render("dev-07-combat-sandbox.png", new Vector2(-3.5f, 2.5f), 6.5f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// DEV-08 layout image: room 1 (all three enemies on, in memory only) and room 2 (pit, spikes, SafeGround), with the
        /// HUD drawn at 2× (1280 × 720). Edit mode: the HUD shows its build-time state (full bar, Tea × 2). Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureCombatHealthFromCommandLine</c>.
        /// </summary>
        public static void CaptureCombatHealthFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(COMBAT_SCENE, OpenSceneMode.Single);
                Canvas hud = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponent<Sightless.Enemies.RhythmEnemy>() != null) root.SetActive(true);
                    if (root.GetComponent<Canvas>() != null) hud = root.GetComponent<Canvas>();
                }
                Render("dev-08-combat-sandbox.png", new Vector2(-1f, 2.5f), 5.625f, hud);
                Render("dev-08-hazard-room.png", new Vector2(26.5f, 2.5f), 7f, hud);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// DEV-06 dialogue images at 2× (1280 × 720), the dialogue driven in edit mode on a made-up clock (layout and text
        /// only; blips, timing and keys are the manual play test): a locked TALK while typing, the V2-01 CHOICE with
        /// "Not yet" selected, the "Saber!" CALL with its Parry key icon (mouse layout), the "Spear!" CALL over an open box with its
        /// Dodge icon in the J / K / L layout, and F1 "eyes closed" with the HUD and the box still showing. Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureDialogueFromCommandLine</c>.
        /// </summary>
        public static void CaptureDialogueFromCommandLine()
        {
            try
            {
                CaptureDialogue();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureDialogue()
        {
            var scene = EditorSceneManager.OpenScene(COMBAT_SCENE, OpenSceneMode.Single);
            Canvas hud = null, dialogueCanvas = null, blackout = null;
            DialogueRunner runner = null;
            DialogueHints hints = null;
            DialogueView view = null;
            InputReader reader = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "HUD") hud = root.GetComponent<Canvas>();
                if (root.name == "Dialogue UI") dialogueCanvas = root.GetComponent<Canvas>();
                if (root.name == "Eyes closed (F1)") blackout = root.GetComponent<Canvas>();
                runner = runner != null ? runner : root.GetComponentInChildren<DialogueRunner>(true);
                hints = hints != null ? hints : root.GetComponentInChildren<DialogueHints>(true);
                view = view != null ? view : root.GetComponentInChildren<DialogueView>(true);
                reader = reader != null ? reader : root.GetComponentInChildren<InputReader>(true);
            }
            if (runner == null || hints == null || view == null || reader == null || hud == null || dialogueCanvas == null
                || blackout == null)
                throw new System.InvalidOperationException("CombatSandbox has no dialogue; run Sightless → Build Combat Sandbox.");

            double now = 0.0;
            runner.SetClock(() => now);
            Invoke(reader, "Awake"); // binds the actions, so key labels come from the real bindings
            Invoke(hints, "OnEnable"); // listens to the runner (idle hint timers)
            var canvases = new[] { hud, dialogueCanvas };
            var center = new Vector2(-1f, 2.5f);

            // 1. Locked TALK, H1-02 being typed.
            runner.PlaySequence(new[] { "H1-01", "H1-02", "H1-03" });
            now = 0.05;
            runner.PressAdvance(now);
            now = 0.10;
            runner.PressAdvance(now);
            now = 0.10 + 0.8;
            RenderDialogue("dev-06-dialogue-talk.png", center, view, canvases);

            // 2. CHOICE V2-01 with "Not yet" selected.
            runner.StopAll();
            now = 10.0;
            runner.Play("V2-01");
            now = 12.0;
            runner.Step(now, false, 0f);
            runner.Sequence.MoveChoice(+1, now);
            RenderDialogue("dev-06-dialogue-choice.png", center, view, canvases);

            // 3. "Saber!" after two Saber hits: Parry icon, mouse layout (RMB).
            runner.StopAll();
            hints.ArmAllHits();
            hints.Tracker.OnPlayerHit(Sightless.Combat.CombatResponse.Parry);
            hints.Tracker.OnPlayerHit(Sightless.Combat.CombatResponse.Parry);
            now = 20.0;
            runner.PlayCall("P2-03");
            RenderDialogue("dev-06-call-icon.png", center, view, canvases);

            // 4. A CALL above an open box (Q8), J / K / L layout: L0-04 open, then "Spear!" with its Dodge icon.
            runner.StopAll();
            hints.Layout.Note(KeyLayout.Jkl);
            hints.Tracker.OnPlayerHit(Sightless.Combat.CombatResponse.Dodge);
            hints.Tracker.OnPlayerHit(Sightless.Combat.CombatResponse.Dodge);
            now = 30.0;
            runner.Play("L0-04");
            now = 31.0;
            runner.Step(now, false, 0f);
            runner.PlayCall("P4-03");
            RenderDialogue("dev-06-call-over-box.png", center, view, canvases);

            // 5. F1 eyes closed: black under the HUD and the dialogue (Q10).
            runner.StopAll();
            now = 50.0;
            runner.PlaySequence(new[] { "L0-01", "L0-02", "L0-03" });
            now = 51.5;
            blackout.gameObject.SetActive(true);
            RenderDialogue("dev-06-eyes-closed.png", center, view, new[] { blackout, hud, dialogueCanvas });
            blackout.gameObject.SetActive(false);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>
        /// LD-01 images of the Prologue scene at 1280 × 720 (layout only, edit mode; the beats, timing and sound are the manual
        /// play test): the yard from above, the opening view with P1-01, each arena at its held camera focus (the bandits,
        /// the Elder, the beam and The Sect Leader switched on in memory, the scene is not saved), a System line on black and
        /// the temporary end screen. Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CapturePrologueFromCommandLine</c>.
        /// </summary>
        public static void CapturePrologueFromCommandLine()
        {
            try
            {
                CapturePrologue();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void CapturePrologue()
        {
            var scene = EditorSceneManager.OpenScene(PROLOGUE_SCENE, OpenSceneMode.Single);
            Canvas hud = null, dialogueCanvas = null, endCanvas = null;
            PrologueDirector director = null;
            DialogueRunner runner = null;
            DialogueView view = null;
            InputReader reader = null;
            ElderActor elder = null;
            PrologueEndScreen end = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "HUD") hud = root.GetComponent<Canvas>();
                if (root.name == "Dialogue UI") dialogueCanvas = root.GetComponent<Canvas>();
                if (root.name == "End screen") endCanvas = root.GetComponent<Canvas>();
                director = director != null ? director : root.GetComponentInChildren<PrologueDirector>(true);
                runner = runner != null ? runner : root.GetComponentInChildren<DialogueRunner>(true);
                view = view != null ? view : root.GetComponentInChildren<DialogueView>(true);
                reader = reader != null ? reader : root.GetComponentInChildren<InputReader>(true);
                elder = elder != null ? elder : root.GetComponentInChildren<ElderActor>(true);
                end = end != null ? end : root.GetComponentInChildren<PrologueEndScreen>(true);
            }
            if (director == null || runner == null || view == null || reader == null || elder == null || end == null
                || hud == null || dialogueCanvas == null || endCanvas == null)
                throw new System.InvalidOperationException("Prologue scene incomplete; run Sightless → Build Prologue.");

            PrologueLayout layout = director.Layout;
            const float VIEW = 5.625f;
            var withHud = new[] { hud };

            // 1. The yard from above: cart, roof A, the gap, roof B (4 u higher), the steps down.
            Render("ld-01-yard-overview.png", new Vector2(28.5f, 7f), 16.6f);

            // 2. The opening view (camera held at the room's left and bottom edges) with P1-01 up.
            double now = 0.0;
            runner.SetClock(() => now);
            Invoke(reader, "Awake");
            runner.PlaySequence(new[] { "P1-01", "P1-02" });
            now = 5.0;
            runner.Step(now, false, 0f);
            RenderDialogue("ld-01-start.png", new Vector2(9f, 4.625f), view, new[] { hud, dialogueCanvas });
            runner.StopAll();
            Invoke(view, "LateUpdate");

            PlayerMotor motor = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                motor = motor != null ? motor : root.GetComponentInChildren<PlayerMotor>(true);
            Transform disciple = motor != null ? motor.transform : null;
            Vector3 discipleStart = disciple != null ? disciple.position : Vector3.zero;
            void PutDisciple(float x)
            {
                if (disciple != null) disciple.position = new Vector3(x, layout.groundFeetY + 0.01f, 0f);
            }

            // 3-4. Arenas A and C at the held focus (spec D: the 20 u section fills the view).
            Render("ld-01-arena-a.png", layout.CameraFocus(PrologueArena.A), VIEW, withHud);
            Render("ld-01-arena-c-roof.png", layout.CameraFocus(PrologueArena.C), VIEW, withHud);

            // 4b. Fix 1 A: the Spearman has run in and stopped 2.5 u from the Disciple at the arena's centre (x 68), with
            // 7.5 u behind it to the right wall (≥ 5 u for the Perfect Dodge pull); the Elder at the left wall.
            var spear = Field<Component>(director, "spearman");
            PutDisciple(layout.arenaACentreX);
            spear.gameObject.SetActive(true);
            Vector3 spearStart = spear.transform.position;
            spear.transform.position = new Vector3(layout.arenaACentreX + 2.5f, layout.groundFeetY, spearStart.z);
            elder.Place(layout.ElderWaitX(PrologueArena.A));
            Render("ld-01-arena-a-spearman.png", layout.CameraFocus(PrologueArena.A), VIEW, withHud);
            spear.transform.position = spearStart;
            spear.gameObject.SetActive(false);
            if (disciple != null) disciple.position = discipleStart;

            // 6. Arena D in beat 6: both bandits shown, the Elder holding at its block x.
            SetActive(director, "banditLeft", true);
            SetActive(director, "banditRight", true);
            elder.Place(layout.elderBlockX);
            Render("ld-01-arena-d.png", layout.CameraFocus(PrologueArena.D), VIEW, withHud);

            // 7. Fix 1 D, before the crack: the Elder ahead at x 147 (the gap between the two beams on columns), turned
            // back; the Disciple stopped at 144.
            PutDisciple(layout.discipleStopX);
            elder.Place(layout.elderLeadX);
            elder.Face(-1);
            Render("ld-01-hall-beam.png", layout.CameraFocus(PrologueArena.Hall), VIEW, withHud);

            // 7a. After the push: the Disciple at 147 where the Elder stood, the Elder pushed to 149.5, the fallen beam
            // on the floor by the Disciple.
            GameObject beam = Field<GameObject>(director, "beam");
            Vector3 beamStart = beam.transform.position;
            beam.transform.position = new Vector3(layout.elderLeadX, layout.groundFeetY, beamStart.z);
            beam.SetActive(true);
            PutDisciple(layout.elderLeadX);
            elder.Place(layout.elderLeadX + 2.5f);
            Render("ld-01-hall-push.png", layout.CameraFocus(PrologueArena.Hall), VIEW, withHud);
            beam.SetActive(false);
            beam.transform.position = beamStart;

            // 7b. ART-06 close-up of the hall: the Disciple in front of the column at x 140, the Elder in front of x 151.
            PutDisciple(140.5f);
            elder.Place(151.5f);
            Render("ld-01-hall-columns.png", new Vector2(145.5f, 3.5f), 4f);

            // 8. The gate in beat 8: The Sect Leader, the cut, the Elder fallen.
            Field<GameObject>(director, "sectLeader").SetActive(true);
            Field<GameObject>(director, "slashFlash").SetActive(true);
            elder.Place(layout.elderGateX);
            elder.Fall();
            Render("ld-01-gate.png", new Vector2(GATE_VIEW_X, 4.625f), VIEW, withHud);

            // 9. A System line (P8-04) as white text on black, over the end screen's black. (World sprites are hidden:
            // in this render the canvases sit in camera space, in the game they are overlays over everything.)
            Field<GameObject>(director, "slashFlash").SetActive(false);
            now = 100.0;
            end.FadeToBlack(0.01f);
            SetBlack(end, 1f);
            runner.PlaySequence(new[] { "P8-04" });
            now = 101.5; // typed, before the 2.5 s auto-close of an unlocked TALK
            runner.Step(now, false, 0f);
            RenderDialogue("ld-01-system-line.png", new Vector2(GATE_VIEW_X, 4.625f), view, new[] { endCanvas, dialogueCanvas });
            runner.StopAll();
            Invoke(view, "LateUpdate");

            // 10. The temporary end screen (no Hub yet).
            end.ShowEnd();
            Render("ld-01-end-screen.png", new Vector2(GATE_VIEW_X, 4.625f), VIEW, new[] { endCanvas });

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>
        /// ART-06 sample, built in memory (no scene saved): a floor of ash-topped stone (x 0–8) joined to clean stone
        /// (x 9–15), an ash step and a clean step, so the ash tops (A/B mixed), the ash corners and the seam between ash and
        /// clean stone can be checked. Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureAshSampleFromCommandLine</c>.
        /// </summary>
        public static void CaptureAshSampleFromCommandLine()
        {
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var ash = AssetDatabase.LoadAssetAtPath<SiblingRuleTile>(CourtyardRuleTileBuilder.ASH_SOLID_PATH);
                var solid = AssetDatabase.LoadAssetAtPath<SiblingRuleTile>(CourtyardRuleTileBuilder.SOLID_PATH);
                if (ash == null || solid == null)
                    throw new System.InvalidOperationException("Courtyard tiles missing; run Sightless/Build Courtyard Rule Tiles.");
                var grid = new GameObject("Grid").AddComponent<Grid>();
                Tilemap map = NewTilemap(grid, "Solid");
                for (int x = 0; x < 16; x++)
                for (int y = 0; y < 3; y++)
                    map.SetTile(new Vector3Int(x, y, 0), x < 9 ? ash : solid);
                for (int x = 2; x < 6; x++)
                for (int y = 3; y < 5; y++)
                    map.SetTile(new Vector3Int(x, y, 0), ash);
                for (int x = 7; x < 12; x++) map.SetTile(new Vector3Int(x, 3, 0), x < 9 ? ash : solid);
                map.RefreshAllTiles();
                Render("art-06-ash-sample.png", new Vector2(8f, 3f), 4.5f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// ART-05 Prologue props and VFX at 1280 × 720 in the built Prologue scene (edit mode, nothing saved; each strip shows
        /// the frame the builder set, the flames each on another frame): the yard flames by the first fire source, the hall
        /// after the crack (burnt beam on the floor, embers above it, flames by the columns) and the reflected darts flying
        /// right then left (flipped). Batchmode entry:
        /// <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureArt05PrologueFromCommandLine</c>.
        /// </summary>
        public static void CaptureArt05PrologueFromCommandLine()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(PROLOGUE_SCENE, OpenSceneMode.Single);
                PrologueDirector director = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    director = director != null ? director : root.GetComponentInChildren<PrologueDirector>(true);
                if (director == null) throw new System.InvalidOperationException("Prologue scene incomplete.");
                PrologueLayout layout = director.Layout;

                Render("art-05-fire-yard.png", new Vector2(10f, 3f), 3f);

                GameObject beam = Field<GameObject>(director, "beam");
                beam.transform.position = new Vector3(layout.elderLeadX, layout.groundFeetY, beam.transform.position.z);
                beam.SetActive(true);
                var dust = Field<Transform>(director, "dust");
                dust.position = new Vector3(layout.elderLeadX, layout.groundFeetY + 2.5f, 0f);
                dust.gameObject.SetActive(true);
                Render("art-05-hall-beam-embers.png", new Vector2(145.5f, 3.5f), 4f);

                var thrower = Field<Component>(director, "dartThrower");
                thrower.gameObject.SetActive(true);
                var darts = Field<Transform>(thrower, "dartVisual");
                darts.gameObject.SetActive(true);
                var dartRenderer = darts.GetComponent<SpriteRenderer>();
                Vector2 at = thrower.transform.position;
                darts.position = new Vector3(at.x - 3f, at.y + 1f, 0f);
                dartRenderer.flipX = false;
                Render("art-05-darts-right.png", new Vector2(at.x, at.y + 0.5f), 3f);
                darts.position = new Vector3(at.x + 3f, at.y + 1f, 0f);
                dartRenderer.flipX = true;
                Render("art-05-darts-left.png", new Vector2(at.x, at.y + 0.5f), 3f);

                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static T Field<T>(object target, string name) where T : class =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target) as T;

        private static void SetActive(object director, string field, bool on)
        {
            var c = Field<Component>(director, field);
            if (c != null) c.gameObject.SetActive(on);
        }

        private static void SetBlack(PrologueEndScreen end, float alpha)
        {
            var black = Field<UnityEngine.UI.Image>(end, "black");
            if (black == null) return;
            Color c = black.color;
            c.a = alpha;
            black.color = c;
        }

        private static void RenderDialogue(string fileName, Vector2 center, DialogueView view, Canvas[] canvases)
        {
            // Twice: the key icon is placed from the text's laid-out characters, known after the first canvas update.
            for (int i = 0; i < 2; i++)
            {
                Invoke(view, "LateUpdate");
                Canvas.ForceUpdateCanvases();
            }
            Render(fileName, center, 5.625f, canvases);
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(target, null);

        private static void BuildGreyboxRoom()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var solid = AssetDatabase.LoadAssetAtPath<TileBase>(SOLID_TILE);
            var oneway = AssetDatabase.LoadAssetAtPath<TileBase>(ONEWAY_TILE);
            if (solid == null || oneway == null)
                throw new System.InvalidOperationException("Greybox rule tiles missing; run Sightless/Build Greybox Rule Tiles first.");

            var grid = new GameObject("Grid").AddComponent<Grid>();
            Tilemap solidMap = NewTilemap(grid, "Solid");
            Tilemap onewayMap = NewTilemap(grid, "OneWay");

            // Room 21 × 11 with a floor, walls, a 4-wide pit, a 5-high step, a ceiling notch.
            for (int x = 0; x < 21; x++)
            {
                if (x < 6 || x > 9) { solidMap.SetTile(new Vector3Int(x, 0, 0), solid); solidMap.SetTile(new Vector3Int(x, 1, 0), solid); }
                solidMap.SetTile(new Vector3Int(x, 10, 0), solid);
            }
            for (int y = 0; y < 11; y++) { solidMap.SetTile(new Vector3Int(0, y, 0), solid); solidMap.SetTile(new Vector3Int(20, y, 0), solid); }
            for (int x = 15; x < 20; x++) for (int y = 2; y < 7; y++) solidMap.SetTile(new Vector3Int(x, y, 0), solid);
            for (int x = 8; x < 11; x++) solidMap.SetTile(new Vector3Int(x, 9, 0), solid);
            for (int x = 2; x < 5; x++) onewayMap.SetTile(new Vector3Int(x, 5, 0), oneway);
            for (int x = 10; x < 13; x++) onewayMap.SetTile(new Vector3Int(x, 4, 0), oneway);

            solidMap.RefreshAllTiles();
            onewayMap.RefreshAllTiles();
        }

        private static Tilemap NewTilemap(Grid grid, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>();
            return map;
        }

        /// <summary>
        /// DEV-14 images at 2× (1280 × 720) of Sandbox/DreamLoopSandbox, rendered in edit mode: the two halves of the map, the
        /// spike pit, the door with the drop hole and the teapot below, the wake at the Ash Shrine half way through the fade in
        /// (darkness taken from the real <see cref="PlayerLifeModel"/> with PlayerHealthConfig's timings, drawn by the real
        /// <see cref="Sightless.UI.ScreenFader"/>), and the Shrine menu at the Gate Shrine with all three Shrines touched.
        /// Batchmode entry: <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureDreamLoopFromCommandLine</c>.
        /// </summary>
        public static void CaptureDreamLoopFromCommandLine()
        {
            try
            {
                CaptureDreamLoop();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureDreamLoop()
        {
            var scene = EditorSceneManager.OpenScene(DreamLoopSandboxBuilder.SCENE_PATH, OpenSceneMode.Single);
            Canvas hud = null, fade = null;
            DreamLoop loop = null;
            Sightless.UI.ShrineMenuView menu = null;
            Sightless.UI.ScreenFader fader = null;
            PlayerHealth health = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "HUD") hud = root.GetComponent<Canvas>();
                if (root.name == "Screen fade") fade = root.GetComponent<Canvas>();
                loop = loop != null ? loop : root.GetComponentInChildren<DreamLoop>(true);
                menu = menu != null ? menu : root.GetComponentInChildren<Sightless.UI.ShrineMenuView>(true);
                fader = fader != null ? fader : root.GetComponentInChildren<Sightless.UI.ScreenFader>(true);
                health = health != null ? health : root.GetComponentInChildren<PlayerHealth>(true);
            }
            if (hud == null || fade == null || loop == null || menu == null || fader == null || health == null)
                throw new System.InvalidOperationException("Run Sightless → Build Dream Loop Sandbox first.");
            Transform player = health.transform;

            Render("dev-14-map-left.png", new Vector2(40f, -1f), 22.5f);
            Render("dev-14-map-right.png", new Vector2(118f, -1f), 22.5f);
            player.position = new Vector3(47f, 0.01f, 0f);
            Render("dev-14-spike-pit.png", new Vector2(52f, 2f), 5.625f, hud);
            player.position = new Vector3(84f, 0.01f, 0f);
            Render("dev-14-door-hole-teapot.png", new Vector2(70f, -5.5f), 9f, hud);

            // Waking at the Ash Shrine, half way through the fade in.
            Shrine ash = loop.AshShrine;
            ash.SetLit(true); // as ShrineInteractor lights it at Start: the Ash Shrine is always touched
            player.position = new Vector3(ash.StandPoint.x - 1.5f, ash.StandPoint.y + 0.01f, 0f); // the Shrine in sight
            var config = AssetDatabase.LoadAssetAtPath<PlayerHealthConfig>("Assets/_Project/Data/Config/PlayerHealthConfig.asset");
            var life = new PlayerLifeModel(config.Timings);
            RespawnPlan plan = RespawnRules.Decide(0, false, new Vector2(31f, 0f), new Vector2(31f, 0f), new Vector2(17f, 0f),
                ash.StandPoint);
            life.BeginDeath(0.0, plan);
            LifeTimings t = life.Timings;
            double halfIn = life.DreamResetAt + t.DreamBlackSeconds + t.DreamFadeInSeconds * 0.5;
            float darkness = life.ScreenDarkness(halfIn);
            System.Func<float> source = () => darkness;
            fader.AddSource(source);
            Invoke(fader, "LateUpdate");
            Render("dev-14-wake-half-black.png", new Vector2(ash.StandPoint.x + 2f, 3f), 5.625f, new[] { hud, fade });
            fader.RemoveSource(source);
            Invoke(fader, "LateUpdate");
            Debug.Log($"[EvidenceScreenshotCapture] wake darkness {darkness:0.00} at {halfIn:0.00} s after death");

            // The menu at the Gate Shrine, every Shrine touched and lit.
            foreach (Shrine s in loop.Shrines)
            {
                loop.State.TouchShrine(s.Id);
                s.SetLit(true);
            }
            Shrine gate = loop.FindShrine(DreamLoopSandboxBuilder.GATE_ID);
            player.position = new Vector3(gate.StandPoint.x - 1.5f, gate.StandPoint.y + 0.01f, 0f); // the lit Shrine in sight
            menu.Open(gate);
            Render("dev-14-shrine-menu.png", new Vector2(gate.StandPoint.x, 3f), 5.625f, hud);
            menu.Close();

            // After the teapot (the real TeaUpgrade on the real model: HUD "× 3") and the door opened from the corridor.
            Invoke(health, "Awake");
            TeaUpgrade.Apply(health.Model);
            foreach (Sightless.UI.TeaCounterView tea in hud.GetComponentsInChildren<Sightless.UI.TeaCounterView>(true))
                Invoke(tea, "LateUpdate");
            foreach (Teapot pot in Object.FindObjectsByType<Teapot>(FindObjectsInactive.Include)) pot.gameObject.SetActive(false);
            ShortcutDoor door = Object.FindObjectsByType<ShortcutDoor>(FindObjectsInactive.Include)[0];
            typeof(ShortcutDoor).GetMethod("Open", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(door, new object[] { false });
            player.position = new Vector3(82f, 0.01f, 0f);
            Render("dev-14-door-open-tea3.png", new Vector2(80f, 3f), 5.625f, hud);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>
        /// ART-08 images at 2× (1280 × 720) of Sandbox/DreamLoopSandbox with the Area 1 background, each from where GameCamera
        /// rests in that room (clamped to the room), the parallax layers put in place for that camera and the scene's own
        /// camera colour: the Ash Shrine lit, the Courtyard Shrine unlit with the closed door, the same view with the door open,
        /// the spike pit, the teapot and the lower floor (solid Night, no sky), and two views 6 u apart to compare the layers.
        /// Batchmode entry: <c>-executeMethod Sightless.EditorTools.EvidenceScreenshotCapture.CaptureArea1BackgroundFromCommandLine</c>.
        /// </summary>
        public static void CaptureArea1BackgroundFromCommandLine()
        {
            try
            {
                CaptureArea1Background();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureArea1Background()
        {
            const float upperY = 4.625f, pitY = 2.625f, lowerY = -7.375f, half = 5.625f;
            EditorSceneManager.OpenScene(DreamLoopSandboxBuilder.SCENE_PATH, OpenSceneMode.Single);
            var background = Object.FindAnyObjectByType<ParallaxBackground>();
            var loop = Object.FindAnyObjectByType<DreamLoop>();
            var health = Object.FindAnyObjectByType<PlayerHealth>();
            var door = Object.FindAnyObjectByType<ShortcutDoor>();
            Camera main = Camera.main;
            if (background == null || loop == null || health == null || door == null || main == null)
                throw new System.InvalidOperationException("Run Sightless → Build Dream Loop Sandbox first.");

            void Shot(string name, float playerX, float floorY, Vector2 camera)
            {
                health.transform.position = new Vector3(playerX, floorY + 0.01f, 0f);
                background.Apply(camera);
                Render($"art-08-{name}.png", camera, half, null, main.backgroundColor);
            }

            loop.AshShrine.SetLit(true); // as ShrineInteractor lights it at Start
            Shot("ash-shrine-lit", 8f, 0f, new Vector2(7.5f, upperY));
            Shot("courtyard-shrine-unlit-door-closed", 67f, 0f, new Vector2(70f, upperY));
            Shot("spike-pit", 48f, 0f, new Vector2(52f, pitY));
            Shot("teapot", 61.5f, -12f, new Vector2(62.5f, lowerY));
            Shot("lower-floor", 82f, -12f, new Vector2(82f, lowerY));
            Shot("parallax-x28", 28f, 0f, new Vector2(28f, upperY));
            Shot("parallax-x34", 34f, 0f, new Vector2(34f, upperY));
            typeof(ShortcutDoor).GetMethod("Open", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(door, new object[] { false });
            Shot("door-open", 77f, 0f, new Vector2(70f, upperY));

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void Render(string fileName, Vector2 center, float orthographicSize, Canvas hud = null) =>
            Render(fileName, center, orthographicSize, hud != null ? new[] { hud } : null);

        private static void Render(string fileName, Vector2 center, float orthographicSize, Canvas[] canvases,
            Color? background = null)
        {
            var camGo = new GameObject("EvidenceCamera");
            var rt = new RenderTexture(WIDTH, HEIGHT, 24, RenderTextureFormat.ARGB32);
            try
            {
                camGo.transform.position = new Vector3(center.x, center.y, -10f);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = orthographicSize;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background ?? VOID;
                cam.targetTexture = rt;
                if (canvases != null)
                {
                    // An overlay canvas is not in a camera render: draw it through this camera at 2× (640 × 360 → 1280 × 720).
                    foreach (Canvas hud in canvases)
                    {
                        hud.renderMode = RenderMode.ScreenSpaceCamera;
                        hud.worldCamera = cam;
                        hud.planeDistance = 1f;
                        hud.scaleFactor = WIDTH / 640f;
                    }
                    Canvas.ForceUpdateCanvases();
                }

                // Render twice: the first render after a scene opens can sample textures
                // before their GPU upload finishes.
                for (int pass = 0; pass < 2; pass++)
                {
                    var request = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, request))
                        RenderPipeline.SubmitRenderRequest(cam, request);
                    else
                        cam.Render();
                }

                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, WIDTH, HEIGHT), 0, 0);
                tex.Apply();
                RenderTexture.active = previous;

                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "production", "qa", "evidence"));
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, fileName);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Debug.Log($"[EvidenceScreenshotCapture] wrote {path}");
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }
    }
}
