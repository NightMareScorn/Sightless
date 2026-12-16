using NUnit.Framework;
using Sightless.Audio;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>DEV-14 spec E, Q5: a strip of N spikes hurts over N × 0.5 u and draws N tiles; spikes and pits sound different.</summary>
    public class SpikeStripTests
    {
        private const string PREFAB = "Assets/_Project/Prefabs/World/Hazard_Spikes.prefab";

        [TestCase(1)]
        [TestCase(5)]
        [TestCase(12)]
        public void Layout_NTiles_ZoneIsNByHalf_SpriteIsNByOne(int n)
        {
            var layout = new SpikeStripLayout(n);

            Assert.AreEqual(new Vector2(n, 0.5f), layout.ZoneSize);
            Assert.AreEqual(new Vector2(0f, 0.25f), layout.ZoneOffset);
            Assert.AreEqual(new Vector2(n, 1f), layout.SpriteSize);
        }

        [Test]
        public void Strip_SetTiles_SizesItsHazardZone_StandingOnTheFloor()
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB));
            try
            {
                go.transform.position = new Vector3(50f, -2f, 0f);
                var strip = go.GetComponent<SpikeStrip>();

                strip.SetTiles(5);
                Rect r = strip.Zone.Bounds;

                Assert.AreEqual(HazardKind.Spikes, strip.Zone.Kind);
                Assert.AreEqual(47.5f, r.xMin, 1e-5f);
                Assert.AreEqual(52.5f, r.xMax, 1e-5f);
                Assert.AreEqual(-2f, r.yMin, 1e-5f);
                Assert.AreEqual(-1.5f, r.yMax, 1e-5f);
                Assert.AreEqual(SpriteDrawMode.Tiled, strip.Sprite.drawMode);
                Assert.AreEqual(new Vector2(5f, 1f), strip.Sprite.size);
                Assert.IsNull(go.GetComponentInChildren<Collider2D>(), "spikes are not solid");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Prefab_UsesTheSpikeTile_ItsBottomOnTheFloor()
        {
            var strip = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB).GetComponent<SpikeStrip>();

            Assert.IsNotNull(strip.Sprite.sprite);
            Assert.AreEqual("Assets/_Project/Art/Tiles/Area1/tile_spikes.png", AssetDatabase.GetAssetPath(strip.Sprite.sprite));
            Assert.AreEqual(strip.transform.position.y, strip.Sprite.bounds.min.y, 1e-4f);
        }

        [Test]
        public void Sounds_SpikesAndPitsAreDifferent()
        {
            Assert.AreEqual(PlayerSound.SpikesHit, PlayerVitalsAudio.SoundFor(HazardKind.Spikes));
            Assert.AreEqual(PlayerSound.PitFall, PlayerVitalsAudio.SoundFor(HazardKind.Pit));
            var config = AssetDatabase.LoadAssetAtPath<PlayerSoundsConfig>("Assets/_Project/Data/Config/PlayerSoundsConfig.asset");
            Assert.AreEqual("sfx_spikes_hit_ph", config.SpikesHitClip.name);
            Assert.AreEqual("sfx_pit_fall_ph", config.PitFallClip.name);
            Assert.AreEqual("sfx_dream_wake_ph", config.DreamWakeClip.name);
        }
    }
}
