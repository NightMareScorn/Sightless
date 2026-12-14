using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-07: the enemy data assets match the spec (GDD 2.3, 3.2, 5.6): health, correct response, Tell 2
    /// offsets measured on the files, pitch variation and every sound slot filled.
    /// </summary>
    public class EnemyAssetTests
    {
        private const string ATTACKS = "Assets/_Project/Data/Attacks/";
        private const string ENEMIES = "Assets/_Project/Data/Enemies/";
        private const float EPS = 1e-5f;

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static void AssertClips(IReadOnlyList<AudioClip> clips, params string[] names)
        {
            Assert.AreEqual(names.Length, clips.Count);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.IsNotNull(clips[i], $"slot {i} is empty");
                Assert.AreEqual(names[i], clips[i].name);
            }
        }

        [TestCase("Enemy_SaberBandit.asset", 70)]
        [TestCase("Enemy_Spearman.asset", 80)]
        [TestCase("Enemy_DartThrower.asset", 40)]
        public void Profile_HasGddHealth_AndOrdinaryWindows(string file, int health)
        {
            // GDD v2.2 5.6 (provisional health); ordinary enemies never guard outside the windows (DEV-26 C).
            var profile = Load<EnemyCombatProfile>(ENEMIES + file);
            Assert.AreEqual(health, profile.MaxHealth);
            Assert.IsFalse(profile.Windows.GuardsOutsideWindows);
            // DEV-28: a Perfect before the last hit only blocks (no Stagger, the combo goes on).
            Assert.IsFalse(profile.Windows.PerfectCutsCombo);
            Assert.AreEqual(0f, profile.Windows.MidComboStaggerSeconds, EPS);
            Assert.AreEqual(1f, profile.Windows.LastHitStaggerSeconds, EPS);
            Assert.AreEqual(0.6f, profile.Windows.OpeningSeconds, EPS);
        }

        [TestCase("Attack_Saber.asset", AttackReachShape.Front, 2f, 2000f, 0f)]
        [TestCase("Attack_Spear.asset", AttackReachShape.Front, 3f, 5000f, 0f)]
        [TestCase("Attack_Darts.asset", AttackReachShape.AroundAimPoint, 1.5f, 10000f, 10f)]
        public void Attack_HasGddReach_TellLowPassFloor_AndMaxRange(string file, AttackReachShape shape, float reach,
            float floorHz, float maxRange)
        {
            // DEV-07 S3b (GDD 2.3, 5.6), S4 (GDD 3.3), T2 (Darts thrown from at most 10 u).
            var attack = Load<AttackDefinition>(ATTACKS + file);
            Assert.AreEqual(shape, attack.ReachShape);
            Assert.AreEqual(reach, attack.ReachUnits, EPS);
            Assert.AreEqual(floorHz, attack.MinTellLowPassHz, EPS);
            Assert.AreEqual(maxRange, attack.MaxRangeUnits, EPS);
        }

        [Test]
        public void Spear_IsAParryFacingTheSpearman_WithTheSharedParrySounds()
        {
            var spear = Load<AttackDefinition>(ATTACKS + "Attack_Spear.asset");

            Assert.AreEqual(CombatResponse.Parry, spear.CorrectResponse, "DEV-28: only the Parry answers an ordinary attack");
            Assert.IsTrue(spear.RequiresFacing, "DEV-28 Q1");
            Assert.AreEqual(1f, spear.LeadTimeSeconds, EPS);
            Assert.AreEqual(0.150f, spear.Tell2OffsetSeconds, EPS);
            Assert.AreEqual(0.03f, spear.PitchVariation, EPS);
            AssertClips(spear.Tell1Clips, "sfx_spear_tell1_a", "sfx_spear_tell1_b");
            AssertClips(spear.Tell2Clips, "sfx_spear_tell2_a", "sfx_spear_tell2_b");
            Assert.AreEqual(0, spear.PerfectResultClips.Count, "DEV-28 Q10: the shared keng");
            Assert.AreEqual(0, spear.PartialResultClips.Count);
        }

        [Test]
        public void Darts_IsAParryFacingTheThrower_WithNoPitchVariation()
        {
            var darts = Load<AttackDefinition>(ATTACKS + "Attack_Darts.asset");

            Assert.AreEqual(CombatResponse.Parry, darts.CorrectResponse);
            Assert.IsTrue(darts.RequiresFacing);
            Assert.AreEqual(1f, darts.LeadTimeSeconds, EPS);
            Assert.AreEqual(0.112f, darts.Tell2OffsetSeconds, EPS);
            Assert.AreEqual(0f, darts.PitchVariation, "pitch is information (GDD 3.2)");
            AssertClips(darts.Tell1Clips, "sfx_darts_tell1");
            AssertClips(darts.Tell2Clips, "sfx_darts_tell2");
            AssertClips(darts.PerfectResultClips, "sfx_darts_cut_b");
            AssertClips(darts.PartialResultClips, "sfx_darts_cut_a");
        }

        [Test]
        public void DartThrower_ReflectsAt30_For15_WithTheReturnSound()
        {
            ReflectedDartsSettings s = Load<EnemyCombatProfile>(ENEMIES + "Enemy_DartThrower.asset").ReflectedDarts;
            Assert.AreEqual(30f, s.Speed, EPS);
            Assert.AreEqual(15, s.Damage);
            Assert.AreEqual(0.1f, s.LaunchDelaySeconds, EPS);
            Assert.IsNotNull(s.ReturnClip);
            Assert.AreEqual("sfx_darts_return", s.ReturnClip.name);
        }

        [Test]
        public void Saber_StillUsesTheSharedParrySounds_AndRequiresFacing()
        {
            var saber = Load<AttackDefinition>(ATTACKS + "Attack_Saber.asset");
            Assert.IsTrue(saber.RequiresFacing);
            Assert.AreEqual(0, saber.PerfectResultClips.Count);
            Assert.AreEqual(0, saber.PartialResultClips.Count);
        }

        // DEV-28 (GDD 3.2, 5.6): Saber 1–3 slashes 0.5 s apart, Spearman 1–2 thrusts 0.6 s, Dart Thrower 1–3 throws 0.6 s.
        [TestCase("Rhythm_SaberBandit.asset", 1, 3, 0.5f)]
        [TestCase("Rhythm_Spearman.asset", 1, 2, 0.6f)]
        [TestCase("Rhythm_DartThrower.asset", 1, 3, 0.6f)]
        public void Rhythm_HasItsRangeOfHits_AndItsGap(string asset, int min, int max, float gap)
        {
            var rhythm = Load<EnemyRhythm>(ATTACKS + asset);
            Assert.AreEqual(min, rhythm.MinHits);
            Assert.AreEqual(max, rhythm.MaxHits);
            Assert.AreEqual(gap, rhythm.HitGapSeconds, EPS);
            Assert.IsEmpty(rhythm.HitPattern, "random, not a fixed pattern");
        }

        // ---------- GDD v2.2 5.6 checks with the real data ----------

        private static StrikeFrameData Strikes() =>
            Load<StrikeConfig>("Assets/_Project/Data/Config/StrikeConfig.asset").ToFrameData();

        [Test]
        public void SaberBandit_CounterPlusAFullCombo_Kills_ButNotWithoutTheLastHit()
        {
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_SaberBandit.asset");
            StrikeFrameData s = Strikes();
            int counterAndTwo = s.Counter.Damage + s.Combo(0).Damage + s.Combo(1).Damage;
            Assert.Less(counterAndTwo, profile.MaxHealth);
            Assert.GreaterOrEqual(counterAndTwo + s.Combo(2).Damage, profile.MaxHealth);
        }

        [Test]
        public void DartThrower_ThreeReflectedVolleys_Kill_TwoDoNot()
        {
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_DartThrower.asset");
            int darts = profile.ReflectedDarts.Damage;
            Assert.AreEqual(15, darts);
            Assert.Less(2 * darts, profile.MaxHealth);
            Assert.GreaterOrEqual(3 * darts, profile.MaxHealth);
        }

        [Test]
        public void Spearman_CounterPlusAFullCombo_DoesNotKill()
        {
            // User decision Q8c: the Spearman is meant to be harder (73 < 80).
            var profile = Load<EnemyCombatProfile>(ENEMIES + "Enemy_Spearman.asset");
            StrikeFrameData s = Strikes();
            Assert.Less(s.Counter.Damage + s.Combo(0).Damage + s.Combo(1).Damage + s.Combo(2).Damage, profile.MaxHealth);
        }

        // ---------- the Prologue's Counter lesson Saber (DEV-26 Q8a) ----------

        private const string LESSON = "Enemy_SaberBandit_PrologueLesson.asset";

        [Test]
        public void LessonSaber_GuardsOutsideWindows_OtherwiseAnOrdinarySaber()
        {
            var lesson = Load<EnemyCombatProfile>(ENEMIES + LESSON);
            var saber = Load<EnemyCombatProfile>(ENEMIES + "Enemy_SaberBandit.asset");
            Assert.IsTrue(lesson.Windows.GuardsOutsideWindows);
            Assert.AreEqual(saber.MaxHealth, lesson.MaxHealth);
            Assert.AreEqual(saber.Windows.PerfectCutsCombo, lesson.Windows.PerfectCutsCombo);
            Assert.AreEqual(saber.Windows.MidComboStaggerSeconds, lesson.Windows.MidComboStaggerSeconds, EPS);
            Assert.AreEqual(saber.Windows.LastHitStaggerSeconds, lesson.Windows.LastHitStaggerSeconds, EPS);
            Assert.AreEqual(saber.Windows.OpeningSeconds, lesson.Windows.OpeningSeconds, EPS);
        }

        [Test]
        public void LessonSaber_TwoPerfectsWithTheirCounters_Kill_OneStaggerDoesNot()
        {
            // One Stagger (1.0 s) holds at most the Counter and combo hits 1 and 2 (hit 3 becomes Active ~1.1 s after the
            // press, outside it: guarded). Two Counters alone already kill.
            var lesson = Load<EnemyCombatProfile>(ENEMIES + LESSON);
            StrikeFrameData s = Strikes();
            Assert.Less(s.Counter.Damage + s.Combo(0).Damage + s.Combo(1).Damage, lesson.MaxHealth);
            Assert.GreaterOrEqual(2 * s.Counter.Damage, lesson.MaxHealth);
        }

        [Test]
        public void PrologueScene_OnlyTheFirstSaberUsesTheLessonProfile()
        {
            string guid = AssetDatabase.AssetPathToGUID(ENEMIES + LESSON);
            string ordinary = AssetDatabase.AssetPathToGUID(ENEMIES + "Enemy_SaberBandit.asset");
            string scene = System.IO.File.ReadAllText("Assets/_Project/Scenes/Prologue.unity");
            Assert.AreEqual(1, Count(scene, guid), "the beat 2-3 Saber");
            Assert.AreEqual(2, Count(scene, ordinary), "the two beat 6 bandits");
        }

        private static int Count(string text, string what)
        {
            int n = 0;
            for (int i = text.IndexOf(what, System.StringComparison.Ordinal); i >= 0;
                 i = text.IndexOf(what, i + what.Length, System.StringComparison.Ordinal)) n++;
            return n;
        }

        // ---------- DEV-27 Tell glint placeholder ----------

        internal const string GLINT_SPRITE = "Assets/_Project/Art/VFX/Combat/vfx_tell_glint.png";

        [Test]
        public void TellGlintSprite_IsANineByNineSingleSprite_PivotCentre_32Ppu()
        {
            var sprite = Load<Sprite>(GLINT_SPRITE);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GLINT_SPRITE);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(32f, sprite.pixelsPerUnit, EPS);
            Assert.AreEqual(9f, sprite.rect.width, EPS);
            Assert.AreEqual(9f, sprite.rect.height, EPS);
            Assert.AreEqual(4.5f, sprite.pivot.x, EPS);
            Assert.AreEqual(4.5f, sprite.pivot.y, EPS);
            Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode);
        }

        [Test]
        public void FeedbackConfig_HasTheSpecValues()
        {
            var cfg = Load<EnemyFeedbackConfig>(ENEMIES + "EnemyFeedbackConfig.asset");
            Assert.AreEqual(0.25f, cfg.GlintLeadSeconds, EPS, "T - 0.25 s for every attack (Q2)");
            Assert.AreEqual(0.2f, cfg.GlintSeconds, EPS);
            Assert.AreEqual(0.3f, cfg.GlintHeight, EPS);
            Assert.AreEqual(0.5f, cfg.GlintEndScale, EPS);
            Assert.AreEqual((Color)new Color32(0xf4, 0xf2, 0xfa, 0xff), cfg.GlintColor);
            Assert.AreSame(Load<Sprite>(GLINT_SPRITE), cfg.GlintSprite);
            Assert.AreEqual(0.1f, cfg.HurtFlashSeconds, EPS);
            Assert.AreEqual(new Color(1f, 0.45f, 0.45f, 1f), cfg.HurtFlashTint);
        }

        [Test]
        public void FeedbackConfig_GlintLead_IsShorterThanEveryAttackLead()
        {
            var cfg = Load<EnemyFeedbackConfig>(ENEMIES + "EnemyFeedbackConfig.asset");
            foreach (string a in new[] { "Attack_Saber.asset", "Attack_Spear.asset", "Attack_Darts.asset" })
                Assert.Less(cfg.GlintLeadSeconds, Load<AttackDefinition>(ATTACKS + a).LeadTimeSeconds, a);
        }

        [TestCase("Assets/_Project/Scenes/Prologue.unity", 5)]
        [TestCase("Assets/_Project/Scenes/Sandbox/CombatSandbox.unity", 3)]
        public void Scenes_EveryEnemyHasATellGlint_AndTheFeedbackConfig(string scenePath, int enemies)
        {
            string glintScript = AssetDatabase.AssetPathToGUID("Assets/_Project/Scripts/Enemies/EnemyTellGlint.cs");
            string cfg = AssetDatabase.AssetPathToGUID(ENEMIES + "EnemyFeedbackConfig.asset");
            string scene = System.IO.File.ReadAllText(scenePath);
            Assert.AreEqual(enemies, Count(scene, "guid: " + glintScript), "one EnemyTellGlint per enemy");
            Assert.AreEqual(2 * enemies, Count(scene, "guid: " + cfg), "feedback on every enemy and its glint");
        }

        private const string ENEMY_ART = "Assets/_Project/Art/Enemies/";

        private static float IdleTop(string kind)
        {
            string lower = kind.ToLowerInvariant();
            Sprite first = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{ENEMY_ART}{kind}/enm_{lower}_idle.png"))
                if (o is Sprite sp && sp.name == $"enm_{lower}_idle_0") first = sp;
            Assert.IsNotNull(first, kind);
            return Sightless.EditorTools.SpriteMeasure.OpaqueTop(first);
        }

        private static List<float> HeadHeights(string scene)
        {
            var found = new List<float>();
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(scene, @"\n  headHeight: ([0-9.eE+-]+)"))
                found.Add(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
            found.Sort();
            return found;
        }

        [Test]
        public void PrologueGlints_SitOverTheTopOfEachEnemysFirstIdleFrame()
        {
            float saber = IdleTop("Saber"), spear = IdleTop("Spear"), dart = IdleTop("Dart");
            var expected = new List<float> { saber, saber, saber, spear, dart }; // lesson Saber, bandits L and R
            expected.Sort();

            List<float> stored = HeadHeights(System.IO.File.ReadAllText("Assets/_Project/Scenes/Prologue.unity"));

            Assert.AreEqual(expected.Count, stored.Count, "one head height per enemy glint");
            for (int i = 0; i < expected.Count; i++) Assert.AreEqual(expected[i], stored[i], 1e-5f);
            foreach (float h in stored)
                Assert.Less(h, PLACEHOLDER_BODY_HEIGHT, "the sprite's head is below the placeholder body top");
        }

        [Test]
        public void SandboxGlints_KeepTheBodyHeight()
        {
            List<float> stored = HeadHeights(System.IO.File.ReadAllText("Assets/_Project/Scenes/Sandbox/CombatSandbox.unity"));
            Assert.AreEqual(3, stored.Count);
            foreach (float h in stored) Assert.AreEqual(0f, h, "0 = the placeholder block's body height");
        }

        private const float PLACEHOLDER_BODY_HEIGHT = 1.8f;
    }
}
