using System.Linq;
using NUnit.Framework;
using Sightless.Audio;
using UnityEditor.SceneManagement;
using UnityEngine;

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
    }
}
