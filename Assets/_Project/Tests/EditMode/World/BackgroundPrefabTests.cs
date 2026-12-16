using System.Linq;
using NUnit.Framework;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.World
{
    /// <summary>
    /// ART-08: Background_Area1 has the far and mid layers with the numbers of the spec and the approved mockup, a Night block
    /// under each image and the Underground block, all drawn behind the level, and nothing solid.
    /// </summary>
    public class BackgroundPrefabTests
    {
        private const string PREFAB = "Assets/_Project/Prefabs/World/Background_Area1.prefab";
        private static readonly Color32 NIGHT = new Color32(0x1b, 0x1a, 0x26, 0xff);

        private GameObject _go;
        private ParallaxBackground _background;

        [SetUp]
        public void SetUp()
        {
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB));
            _background = _go.GetComponent<ParallaxBackground>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static SpriteRenderer Fill(ParallaxLayer layer) =>
            layer.GetComponentsInChildren<SpriteRenderer>().Single(r => r != layer.Image);

        [TestCase(0, "bg_area1_far", 0.9f, 0.95f, -1.3125f, 60f)]
        [TestCase(1, "bg_area1_mid", 0.65f, 0.85f, -2.3125f, 69.5f)]
        public void Layer_HasItsImageScrollAndHeight(int index, string sprite, float scrollX, float scrollY, float baseY,
            float width)
        {
            Assert.AreEqual(2, _background.Layers.Count);
            ParallaxLayer layer = _background.Layers[index];

            Assert.AreEqual(sprite, layer.Image.sprite.name);
            Assert.AreEqual(new Vector2(scrollX, scrollY), layer.Scroll);
            Assert.AreEqual(baseY, layer.BaseY, 1e-5f);
            Assert.AreEqual(4.625f, layer.ReferenceY, 1e-5f);
            Assert.AreEqual(SpriteDrawMode.Tiled, layer.Image.drawMode);
            Assert.AreEqual(new Vector2(width, 11.25f), layer.Image.size);
        }

        [Test]
        public void Order_FarThenMidThenUnderground_AllBehindTheLevel()
        {
            ParallaxLayer far = _background.Layers[0], mid = _background.Layers[1];
            int[] order =
            {
                Fill(far).sortingOrder, far.Image.sortingOrder, Fill(mid).sortingOrder, mid.Image.sortingOrder,
                _background.Underground.sortingOrder,
            };

            CollectionAssert.AreEqual(new[] { -101, -100, -91, -90, -80 }, order);
            Assert.AreEqual(5, _go.GetComponentsInChildren<SpriteRenderer>().Length);
            Assert.IsEmpty(_go.GetComponentsInChildren<Collider2D>());
        }

        [TestCase(4.625f)]
        [TestCase(-13.375f)]
        [TestCase(18f)]
        public void NightFill_StartsAtTheImageBottom_AndCoversTheViewBelow(float cameraY)
        {
            _background.Apply(new Vector2(37f, cameraY));

            foreach (ParallaxLayer layer in _background.Layers)
            {
                Bounds fill = Fill(layer).bounds, image = layer.Image.bounds;
                Assert.AreEqual((Color)NIGHT, Fill(layer).color);
                Assert.AreEqual(layer.transform.position.y, image.min.y, 1e-4f, "the image stands on its bottom");
                Assert.AreEqual(image.min.y, fill.max.y, 1e-4f, "no gap");
                Assert.LessOrEqual(fill.min.y, cameraY - 5.625f);
                Assert.LessOrEqual(fill.min.x, 37f - 10f);
                Assert.GreaterOrEqual(fill.max.x, 37f + 10f);
            }
        }

        [Test]
        public void Underground_StandsStill_ItsTopAtGroundY()
        {
            _go.transform.position = new Vector3(0f, 4f, 0f);
            _background.SetGroundY(-5f);
            _background.Apply(new Vector2(300f, -13f));
            Bounds b = _background.Underground.bounds;

            Assert.AreEqual((Color)NIGHT, _background.Underground.color);
            Assert.AreEqual(-1f, b.max.y, 1e-3f, "floor 4, ground 5 u below it");
            Assert.LessOrEqual(b.min.x, -20f);
            Assert.GreaterOrEqual(b.max.x, 420f, "Area 1 is 406 u wide");
            Assert.LessOrEqual(b.min.y, -40f);
        }
    }
}
