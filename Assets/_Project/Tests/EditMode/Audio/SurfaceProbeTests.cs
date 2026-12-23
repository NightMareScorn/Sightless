using System.Linq;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sightless.Tests.Audio
{
    /// <summary>AUD-04 fix: the footstep surface is Wood on a one-way platform or in a wood zone, else Stone.</summary>
    public sealed class SurfaceProbeTests
    {
        [TestCase(false, false, PresenceSurface.Stone)]
        [TestCase(true, false, PresenceSurface.Wood)]
        [TestCase(false, true, PresenceSurface.Wood)]
        [TestCase(true, true, PresenceSurface.Wood)]
        public void Choose_OneWayOrZoneIsWood_ElseStone(bool oneWay, bool zone, PresenceSurface expected) =>
            Assert.AreEqual(expected, SurfaceProbe.Choose(oneWay, zone));

        [TestCase(false, true, MovementAction.None, false)]
        [TestCase(true, false, MovementAction.None, false)]
        [TestCase(true, true, MovementAction.Roll, false)]
        [TestCase(true, true, MovementAction.AirDash, false)]
        [TestCase(true, true, MovementAction.HardLanding, false)]
        [TestCase(true, true, MovementAction.None, true)]
        public void GroundLocomotion_ControlsStride(bool before, bool after, MovementAction action, bool expected)
        {
            const float stride = 2.2f;
            float distance = stride / 2f;
            bool eligible = PlayerMotor.IsFootstepMovement(before, after, action);
            Assert.AreEqual(expected, DiscipleSceneAudio.AdvanceStride(ref distance, -stride / 2f, eligible, stride));
            Assert.AreEqual(0f, distance, 0.0001f);
        }

        [Test]
        public void Prologue_OneWayIsWood_AndGroundIsStone()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Prologue.unity", OpenSceneMode.Single);
            try
            {
                Physics2D.SyncTransforms();
                var probe = new SurfaceProbe();
                foreach (var name in new[] { "Ground", "OneWay" })
                {
                    Tilemap tilemap = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude).Single(t => t.name == name);
                    bool wood = name == "OneWay";
                    var expected = wood ? PresenceSurface.Wood : PresenceSurface.Stone;
                    var collider = tilemap.GetComponent<CompositeCollider2D>();
                    Assert.IsNotNull(collider, name);
                    Assert.AreEqual(wood, SurfaceProbe.IsOneWay(collider), name);
                    Bounds bounds = collider.bounds;
                    bool found = false;
                    for (float x = bounds.min.x + 0.5f; x < bounds.max.x; x += 1f)
                    {
                        var origin = new Vector2(x, bounds.max.y + 0.5f);
                        var hit = Physics2D.RaycastAll(origin, Vector2.down, bounds.size.y + 1f)
                            .FirstOrDefault(h => h.collider == collider && h.normal.y > 0.5f);
                        if (hit.collider == null || probe.At(hit.point) != expected) continue;
                        found = true;
                        break;
                    }
                    Assert.IsTrue(found, name);
                }
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }

        private static GameObject Box(string name, Vector2 center, Vector2 size, bool trigger, params System.Type[] more)
        {
            var go = new GameObject(name);
            var box = go.AddComponent<BoxCollider2D>(); // before SurfaceZone, which requires a collider
            box.size = size;
            box.isTrigger = trigger;
            foreach (System.Type t in more) go.AddComponent(t);
            go.transform.position = center;
            return go;
        }

        [Test]
        public void At_StandingInAWoodZone_IsWood_OnPlainGroundStone_OnOneWayWood()
        {
            var floor = Box("floor", new Vector2(10f, -0.5f), new Vector2(20f, 1f), false); // x 0..20, apart from the platform
            var zone = Box("zone", new Vector2(10f, 0.25f), new Vector2(4f, 1.5f), true, typeof(SurfaceZone));
            var platform = Box("platform", new Vector2(-10f, -0.5f), new Vector2(4f, 1f), false, typeof(PlatformEffector2D));
            try
            {
                platform.GetComponent<PlatformEffector2D>().useOneWay = true;
                Physics2D.SyncTransforms();
                var probe = new SurfaceProbe();
                Assert.AreEqual(PresenceSurface.Stone, probe.At(new Vector3(2f, 0f, 0f)), "plain ground");
                Assert.AreEqual(PresenceSurface.Wood, probe.At(new Vector3(10f, 0f, 0f)), "inside the zone");
                Assert.AreEqual(PresenceSurface.Stone, probe.At(new Vector3(13f, 0f, 0f)), "beside the zone");
                Assert.AreEqual(PresenceSurface.Wood, probe.At(new Vector3(-10f, 0f, 0f)), "one-way platform");
            }
            finally
            {
                foreach (GameObject g in new[] { floor, zone, platform }) Object.DestroyImmediate(g);
            }
        }

        [Test]
        public void Area1_R8Bridge_IsWoodUnderTheSpearman_LedgesAndR1AreStone()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Area1.unity", OpenSceneMode.Single);
            try
            {
                Physics2D.SyncTransforms();
                var probe = new SurfaceProbe();
                foreach (float x in new[] { 153.5f, 156.5f, 159.5f, 164.5f, 171.5f })
                    Assert.AreEqual(PresenceSurface.Wood, probe.At(new Vector3(x, -18f, 0f)), $"bridge x {x}");
                foreach (float x in new[] { 150.5f, 161.5f, 172.5f, 175.5f })
                    Assert.AreEqual(PresenceSurface.Stone, probe.At(new Vector3(x, -18f, 0f)), $"ledge or gap x {x}");
                Assert.IsNotEmpty(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SurfaceZone>(true)));
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }

        [Test]
        public void Area1_R8Bridge_ShowsTheBeam_OverASolidNonOneWayDeck_AndLedgeEndsStayStone()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Area1.unity", OpenSceneMode.Single);
            try
            {
                Physics2D.SyncTransforms();
                Tilemap ground = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include).Single(t => t.name == "Ground");
                Tilemap oneWay = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include).Single(t => t.name == "OneWay");
                Tilemap deck = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include).Single(t => t.name == "R8 bridge deck");
                Assert.IsNull(deck.GetComponent<Collider2D>(), "the beam drawing has no collider");
                Assert.IsNull(deck.GetComponent<PlatformEffector2D>());
                var probe = new SurfaceProbe();
                var cells = Enumerable.Range(153, 7).Concat(Enumerable.Range(164, 8)).ToArray();
                int shown = 0;
                foreach (Vector3Int c in deck.cellBounds.allPositionsWithin) if (deck.HasTile(c)) shown++;
                Assert.AreEqual(cells.Length, shown, "only the deck cells show the beam");
                foreach (int x in cells)
                {
                    var cell = new Vector3Int(x, -19, 0);
                    Assert.AreEqual("tile_courtyard_oneway", deck.GetTile(cell).name, $"beam at {x}");
                    Assert.AreEqual(Tile.ColliderType.Grid, ground.GetColliderType(cell), $"solid at {x}");
                    Assert.IsNull(ground.GetSprite(cell), $"no stone drawn at {x}");
                    Assert.IsFalse(oneWay.HasTile(cell), $"not a one-way cell at {x}");
                    RaycastHit2D hit = Physics2D.RaycastAll(new Vector2(x + 0.5f, -17.5f), Vector2.down, 2f).FirstOrDefault(h => !h.collider.isTrigger);
                    Assert.IsNotNull(hit.collider, $"floor at {x}");
                    Assert.IsFalse(SurfaceProbe.IsOneWay(hit.collider), $"not one-way at {x}");
                    Assert.AreEqual(-18f, hit.point.y, 0.01f, $"top height at {x}");
                    Assert.AreEqual(PresenceSurface.Wood, probe.At(new Vector3(x + 0.5f, -18f, 0f)), $"wood at {x}");
                }
                foreach (int x in new[] { 148, 172, 173 })
                    Assert.AreEqual("tile_courtyard_ash_solid", ground.GetTile(new Vector3Int(x, -19, 0)).name, $"ledge stone at {x}");
                Assert.AreNotEqual(ground.GetSprite(new Vector3Int(173, -19, 0)), ground.GetSprite(new Vector3Int(172, -19, 0)),
                    "the ledge end at 172 is an end piece, not an interior tile");
            }
            finally { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        }
    }
}
