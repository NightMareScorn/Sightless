using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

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

        private static void Render(string fileName, Vector2 center, float orthographicSize, Canvas hud = null)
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
                cam.backgroundColor = VOID;
                cam.targetTexture = rt;
                if (hud != null)
                {
                    // An overlay canvas is not in a camera render: draw it through this camera at 2× (640 × 360 → 1280 × 720).
                    hud.renderMode = RenderMode.ScreenSpaceCamera;
                    hud.worldCamera = cam;
                    hud.planeDistance = 1f;
                    hud.scaleFactor = WIDTH / 640f;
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
