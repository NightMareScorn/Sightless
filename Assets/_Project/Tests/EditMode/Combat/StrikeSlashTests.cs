using System.Linq;
using NUnit.Framework;
using Sightless.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>ART-14: the slash picture of a Strike: which frame shows when, which sheet, and the prefab wiring.</summary>
    public class StrikeSlashTests
    {
        private const double ACTIVE_AT = 10.0;
        private const double ACTIVE_SECONDS = 5.0 / 60.0;
        private const double TAIL = 2.0 / 60.0;

        private static int At(double secondsAfterActiveStart) =>
            StrikeSlashTiming.Frame(ACTIVE_AT + secondsAfterActiveStart, ACTIVE_AT, ACTIVE_SECONDS, TAIL);

        [Test]
        public void Frame_BeforeActive_IsHidden() => Assert.AreEqual(-1, At(-0.001));

        [Test]
        public void Frame_DuringActive_IsFrame0()
        {
            Assert.AreEqual(0, At(0.0));
            Assert.AreEqual(0, At(ACTIVE_SECONDS - 0.0005));
        }

        [Test]
        public void Frame_AfterActive_ShowsFrames1And2ForTwoGameFramesEach_ThenHides()
        {
            Assert.AreEqual(1, At(ACTIVE_SECONDS));
            Assert.AreEqual(1, At(ACTIVE_SECONDS + TAIL - 0.0005));
            Assert.AreEqual(2, At(ACTIVE_SECONDS + TAIL));
            Assert.AreEqual(2, At(ACTIVE_SECONDS + 2 * TAIL - 0.0005));
            Assert.AreEqual(-1, At(ACTIVE_SECONDS + 2 * TAIL));
        }

        [Test]
        public void Frame_TimesFollowTheStrikeConfig()
        {
            // Arrange: hit 3 of the config (11/6/30 at 60 fps): Active 6 frames, tail 2 frames each.
            var config = AssetDatabase.LoadAssetAtPath<StrikeConfig>("Assets/_Project/Data/Config/StrikeConfig.asset");
            StrikeFrameData data = config.ToFrameData();
            double active = data.Seconds(data.Combo(2).ActiveFrames);
            double tail = data.Seconds(StrikeSlashTiming.TAIL_GAME_FRAMES);

            // Act / Assert
            Assert.AreEqual(6.0 / 60.0, active, 1e-9);
            Assert.AreEqual(0, StrikeSlashTiming.Frame(active - 1e-4, 0, active, tail));
            Assert.AreEqual(1, StrikeSlashTiming.Frame(active + 1e-4, 0, active, tail));
        }

        [TestCase(StrikeKind.Combo, 0, 0), TestCase(StrikeKind.Combo, 1, 1), TestCase(StrikeKind.Combo, 2, 2),
         TestCase(StrikeKind.Air, -1, 0), TestCase(StrikeKind.Counter, -1, 3)]
        public void SheetIndex_PicksTheSheetOfTheMove(StrikeKind kind, int comboIndex, int expected) =>
            Assert.AreEqual(expected, StrikeSlashTiming.SheetIndex(kind, comboIndex));

        [TestCase("vfx_slash_strike1"), TestCase("vfx_slash_strike2"), TestCase("vfx_slash_strike3"), TestCase("vfx_slash_counter")]
        public void Sheet_IsThree48x64Frames_PivotLeftCentre_At32Ppu(string sheet)
        {
            string path = $"Assets/_Project/Art/VFX/Combat/{sheet}.png";
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToArray();
            Assert.AreEqual(3, sprites.Length);
            foreach (Sprite s in sprites)
            {
                Assert.AreEqual(new Vector2(48, 64), s.rect.size, s.name);
                Assert.AreEqual(new Vector2(0f, 0.5f), s.pivot / s.rect.size, s.name);
                Assert.AreEqual(32f, s.pixelsPerUnit, s.name);
                Assert.AreEqual(new Vector2(1.5f, 2f), (Vector2)s.bounds.size, s.name + ": the sprite is the 1.5 x 2 u reach box");
            }
            Assert.AreEqual(FilterMode.Point, AssetDatabase.LoadAssetAtPath<Texture2D>(path).filterMode);
        }

        [Test]
        public void PlayerPrefab_HasTheSlashVisual_WithFourSheetsAndAHiddenRendererAboveTheBody()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
            var visual = prefab.GetComponent<StrikeSlashVisual>();
            Assert.IsNotNull(visual);
            var so = new SerializedObject(visual);
            foreach (string field in new[] { "strike1", "strike2", "strike3", "counter" })
            {
                SerializedProperty p = so.FindProperty(field);
                Assert.AreEqual(3, p.arraySize, field);
                for (int i = 0; i < 3; i++) Assert.IsNotNull(p.GetArrayElementAtIndex(i).objectReferenceValue, $"{field}[{i}]");
            }

            var slash = (SpriteRenderer)so.FindProperty("slash").objectReferenceValue;
            Assert.IsNotNull(slash);
            Assert.IsFalse(slash.enabled, "hidden until a Strike is swung");
            SpriteRenderer body = prefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Sprite");
            Assert.AreEqual(body.sortingLayerID, slash.sortingLayerID);
            Assert.Greater(slash.sortingOrder, body.sortingOrder, "drawn over the Disciple");
            Assert.IsNull(slash.GetComponent<Collider2D>(), "no collision");
        }
    }
}
