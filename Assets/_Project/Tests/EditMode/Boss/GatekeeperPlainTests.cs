using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.Core;
using Sightless.Enemies;
using Sightless.UI;
using Sightless.World;

namespace Sightless.Tests.Boss
{
    /// <summary>DEV-15: the Gatekeeper's patterns, times, positioning and guard counter as plain numbers.</summary>
    public class GatekeeperPlainTests
    {
        private const int DRAWS = 60000;

        // ---------- patterns ----------

        [Test]
        public void Table_HasTheTenPatternsOfTheDesign_AllValid()
        {
            Assert.AreEqual(10, GatekeeperPatterns.All.Length);
            CollectionAssert.AreEqual(new[] { 3, 2, 2, 2, 2, 2, 2, 2, 1, 1 }, GatekeeperPatterns.All.Select(p => p.Weight).ToArray());
            foreach (GatekeeperPattern p in GatekeeperPatterns.All) Assert.IsTrue(p.IsValid);
            Assert.AreEqual(new[] { GatekeeperHit.Darts, GatekeeperHit.Slash, GatekeeperHit.Heavy }, GatekeeperPatterns.All[9].Hits);
        }

        [Test]
        public void Validity_HeavyOnlyLast_DartsOnlyFirstOrLast()
        {
            var h = GatekeeperHit.Heavy;
            var d = GatekeeperHit.Darts;
            var s = GatekeeperHit.Slash;
            Assert.IsFalse(new GatekeeperPattern(1, h, s).IsValid, "Heavy first");
            Assert.IsFalse(new GatekeeperPattern(1, s, h, s).IsValid, "Heavy in the middle");
            Assert.IsFalse(new GatekeeperPattern(1, s, d, s).IsValid, "Darts in the middle");
            Assert.IsTrue(new GatekeeperPattern(1, d, s, h).IsValid);
        }

        [Test]
        public void Picker_WeightsShowOverManyDraws()
        {
            var picker = new GatekeeperPatternPicker(7);
            var counts = new int[10];
            for (int i = 0; i < DRAWS; i++) counts[picker.Next()]++;

            int totalWeight = GatekeeperPatterns.All.Sum(p => p.Weight);
            for (int i = 0; i < 10; i++)
            {
                double expected = (double)GatekeeperPatterns.All[i].Weight / totalWeight;
                Assert.AreEqual(expected, (double)counts[i] / DRAWS, expected * 0.15, $"pattern {i + 1}");
            }
        }

        [Test]
        public void Picker_NeverTheSamePatternThreeTimesInARow()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var picker = new GatekeeperPatternPicker(seed);
                int a = -1, b = -1;
                for (int i = 0; i < 5000; i++)
                {
                    int c = picker.Next();
                    Assert.IsFalse(a == b && b == c, $"seed {seed}, draw {i}");
                    a = b;
                    b = c;
                }
            }
        }

        [Test]
        public void Picker_NeverThreeInARow_EvenWithTwoPatterns()
        {
            var two = new[] { new GatekeeperPattern(50, GatekeeperHit.Slash, GatekeeperHit.Slash),
                new GatekeeperPattern(1, GatekeeperHit.Thrust, GatekeeperHit.Thrust) };
            var picker = new GatekeeperPatternPicker(3, two);
            int run = 0, last = -1;
            for (int i = 0; i < 3000; i++)
            {
                int c = picker.Next();
                run = c == last ? run + 1 : 1;
                last = c;
                Assert.LessOrEqual(run, 2);
            }
        }

        [Test]
        public void Picker_DrawnPatterns_KeepTheRules()
        {
            var picker = new GatekeeperPatternPicker(11);
            for (int i = 0; i < 2000; i++)
            {
                GatekeeperPattern p = picker.Pattern(picker.Next());
                for (int k = 0; k < p.Hits.Length; k++)
                {
                    if (p.Hits[k] == GatekeeperHit.Heavy) Assert.AreEqual(p.Hits.Length - 1, k, "Heavy only last");
                    if (p.Hits[k] == GatekeeperHit.Darts) Assert.IsTrue(k == 0 || k == p.Hits.Length - 1, "Darts first or last");
                }
            }
        }

        [Test]
        public void Picker_DartsOpenerRedraw_OnlyPatterns5And10_AndNeverThreeInARow()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var picker = new GatekeeperPatternPicker(seed);
                int before = -1, last = -1;
                for (int i = 0; i < 40; i++)
                {
                    picker.Next(); // the pending pick, taken back by the redraw
                    int pick = picker.NextDartsOpener();
                    Assert.IsTrue(picker.Pattern(pick).OpensWithDarts, "seed " + seed);
                    Assert.IsFalse(pick == last && last == before, "three in a row, seed " + seed);
                    before = last;
                    last = pick;
                }
            }
        }

        [Test]
        public void Picker_DartsOpenerRedraw_UsesTheWeights_2To1()
        {
            int pattern5 = 0, pattern10 = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var picker = new GatekeeperPatternPicker(seed);
                picker.Next();
                int pick = picker.NextDartsOpener();
                if (pick == 4) pattern5++;
                else if (pick == 9) pattern10++;
            }
            Assert.AreEqual(600, pattern5 + pattern10);
            Assert.Greater(pattern5, pattern10 * 1.5, "weight 2 against weight 1");
        }

        [Test]
        public void Picker_SameSeed_SameSequence_OtherSeed_Differs()
        {
            int[] Run(int seed)
            {
                var p = new GatekeeperPatternPicker(seed);
                return Enumerable.Range(0, 200).Select(_ => p.Next()).ToArray();
            }
            CollectionAssert.AreEqual(Run(42), Run(42));
            CollectionAssert.AreNotEqual(Run(42), Run(43));
        }

        // ---------- timings ----------

        [Test]
        public void Gap_ByTheTypeOfTheHit()
        {
            Assert.AreEqual(0.5, GatekeeperTimings.GapBefore(GatekeeperHit.Slash, GatekeeperHit.Slash, 1));
            Assert.AreEqual(0.6, GatekeeperTimings.GapBefore(GatekeeperHit.Thrust, GatekeeperHit.Thrust, 1));
            Assert.AreEqual(0.6, GatekeeperTimings.GapBefore(GatekeeperHit.Heavy, GatekeeperHit.Slash, 2));
            Assert.AreEqual(0.9, GatekeeperTimings.GapBefore(GatekeeperHit.Darts, GatekeeperHit.Slash, 2), "Darts as last hit");
            Assert.AreEqual(0.9, GatekeeperTimings.GapBefore(GatekeeperHit.Slash, GatekeeperHit.Darts, 1), "melee after a Darts opener");
            Assert.AreEqual(0.9, GatekeeperTimings.GapBefore(GatekeeperHit.Heavy, GatekeeperHit.Darts, 2), "Heavy after Darts");
        }

        [Test]
        public void Rest_Is1_2Seconds_ThenShortensUnderHalfHealth()
        {
            Assert.AreEqual(1.2, GatekeeperTimings.RestSeconds(300, 300));
            Assert.AreEqual(1.2, GatekeeperTimings.RestSeconds(150, 300), "exactly half is not under half");
            Assert.AreEqual(0.8, GatekeeperTimings.RestSeconds(149, 300));
            Assert.AreEqual(0.8, GatekeeperTimings.RestSeconds(1, 300));
        }

        [Test]
        public void Layout_Tell1_1_1SecondsBeforeTheOpener_KindsAndGapsFollowThePattern()
        {
            // Darts, Slash, Heavy (pattern 10)
            GatekeeperCombo c = GatekeeperTimings.Layout(GatekeeperPatterns.All[9], 10.0);

            Assert.AreEqual(3, c.Attacks.Count);
            Assert.AreEqual(11.1, c.Attacks[0].ActiveTime, 1e-9);
            Assert.AreEqual(12.0, c.Attacks[1].ActiveTime, 1e-9, "melee after a Darts opener: 0.9");
            Assert.AreEqual(12.6, c.Attacks[2].ActiveTime, 1e-9, "Heavy: 0.6");
            CollectionAssert.AreEqual(new[] { (int)GatekeeperHit.Darts, (int)GatekeeperHit.Slash, (int)GatekeeperHit.Heavy },
                c.Attacks.Select(a => a.Kind).ToArray());
            Assert.IsTrue(c.Attacks[0].PlaysTell1);
            Assert.IsFalse(c.Attacks[1].PlaysTell1);
            Assert.IsTrue(c.Attacks[2].IsLastHit);
            Assert.AreEqual(3, c.Attacks[1].ComboHits);
            Assert.AreEqual(1.1 + 0.9, c.Attacks[1].LeadFromTell1, 1e-9);
        }

        [Test]
        public void Layout_LungeAfterDartsOpener_BackstepBeforeDartsLast_BothBeforeTheirTell2()
        {
            GatekeeperCombo lunge = GatekeeperTimings.Layout(GatekeeperPatterns.All[4], 0.0); // Darts, Slash, Slash
            GatekeeperCombo back = GatekeeperTimings.Layout(GatekeeperPatterns.All[5], 0.0);  // Slash, Slash, Darts

            Assert.AreEqual(1, lunge.Steps.Count);
            Assert.AreEqual(GatekeeperStepKind.Lunge, lunge.Steps[0].Kind);
            Assert.LessOrEqual(lunge.Steps[0].Seconds, 0.3);
            Assert.AreEqual(lunge.Attacks[0].ActiveTime, lunge.Steps[0].Start, 1e-9, "from the Darts hit");
            Assert.LessOrEqual(lunge.Steps[0].Start + lunge.Steps[0].Seconds, lunge.Attacks[1].ActiveTime - 0.25);

            Assert.AreEqual(1, back.Steps.Count);
            Assert.AreEqual(GatekeeperStepKind.Backstep, back.Steps[0].Kind);
            Assert.AreEqual(0.25, back.Steps[0].Seconds);
            Assert.GreaterOrEqual(back.Steps[0].Start, back.Attacks[1].ActiveTime);
            Assert.LessOrEqual(back.Steps[0].Start + back.Steps[0].Seconds, back.Attacks[2].ActiveTime - 0.25);
            Assert.AreEqual(back.Attacks[1].ActiveTime + 0.9, back.Attacks[2].ActiveTime, 1e-9);
        }

        [Test]
        public void Layout_MeleeOnlyCombos_HaveNoSteps()
        {
            foreach (int i in new[] { 0, 1, 2, 3, 6, 7, 8 })
                Assert.AreEqual(0, GatekeeperTimings.Layout(GatekeeperPatterns.All[i], 0.0).Steps.Count, $"pattern {i + 1}");
        }

        // ---------- positioning ----------

        [Test]
        public void Positioning_MeleeOpenerWalksUntilInReach()
        {
            Assert.AreEqual(GatekeeperMove.Walk, GatekeeperPositioning.Decide(false, false, 6f, false));
            Assert.AreEqual(GatekeeperMove.Ready, GatekeeperPositioning.Decide(false, true, 1.5f, false));
        }

        [Test]
        public void Positioning_DartsOpenerKeepsAbout5Units()
        {
            Assert.AreEqual(GatekeeperMove.Backstep, GatekeeperPositioning.Decide(true, false, 3.4f, false), "closer than 3.5");
            Assert.AreEqual(GatekeeperMove.Ready, GatekeeperPositioning.Decide(true, false, 3.5f, false));
            Assert.AreEqual(GatekeeperMove.Ready, GatekeeperPositioning.Decide(true, false, 7f, false));
            Assert.AreEqual(GatekeeperMove.Walk, GatekeeperPositioning.Decide(true, false, 7.1f, false), "farther than 7");
            Assert.AreEqual(GatekeeperMove.Walk, GatekeeperPositioning.Decide(true, false, 6f, true), "walking on until ~5");
            Assert.AreEqual(GatekeeperMove.Ready, GatekeeperPositioning.Decide(true, false, 5f, true));
        }

        [Test]
        public void Backstep_Is3UnitsAwayFromThePlayer_NeverThroughTheWall()
        {
            Assert.AreEqual(420f, GatekeeperPositioning.BackstepTarget(417f, -1, 3f, 405f, 421f), "player on the left: it goes right");
            Assert.AreEqual(414f, GatekeeperPositioning.BackstepTarget(417f, 1, 3f, 405f, 421f), "player on the right: it goes left");
            Assert.AreEqual(421f, GatekeeperPositioning.BackstepTarget(419f, -1, 3f, 405f, 421f), "wall at 421");
            Assert.AreEqual(405f, GatekeeperPositioning.BackstepTarget(407f, 1, 3f, 405f, 421f), "wall at 405");
        }

        [Test]
        public void Lunge_EndsAt1_5UnitsFromThePlayer_AndNeverBacksOff()
        {
            Assert.AreEqual(411.5f, GatekeeperPositioning.LungeTarget(417f, 410f, 1.5f, 405f, 421f), 1e-4f);
            Assert.AreEqual(412f, GatekeeperPositioning.LungeTarget(412f, 411f, 1.5f, 405f, 421f), 1e-4f, "closer already: stays");
        }

        // ---------- guard counter ----------

        [Test]
        public void GuardedStrikes_ThreeWithinOneSecond_Trigger()
        {
            var g = new GuardedStrikeTracker();
            Assert.IsFalse(g.Record(10.0));
            Assert.IsFalse(g.Record(10.4));
            Assert.IsTrue(g.Record(10.9));
        }

        [Test]
        public void GuardedStrikes_SlowerThanOneSecond_DoNotTrigger_AndTheCountStartsOverAfterATrigger()
        {
            var g = new GuardedStrikeTracker();
            Assert.IsFalse(g.Record(0.0));
            Assert.IsFalse(g.Record(0.6));
            Assert.IsFalse(g.Record(1.2), "0 → 1.2 is longer than 1 s");
            Assert.IsTrue(g.Record(1.5), "0.6, 1.2, 1.5");
            Assert.IsFalse(g.Record(1.6), "started over");
        }

        // ---------- health bar ----------

        [Test]
        public void BossBar_FillFollowsHealthAtOnce_200Px()
        {
            var bar = new BossHealthBarModel(300);
            Assert.AreEqual(200, bar.FillPx);
            bar.SetHealth(150);
            Assert.AreEqual(100, bar.FillPx);
            bar.SetHealth(1);
            Assert.AreEqual(1, bar.FillPx, "alive: at least one pixel");
            bar.SetHealth(0);
            Assert.AreEqual(0, bar.FillPx);
        }

        [Test]
        public void BossBar_ShownAtTheStart_HiddenOnResetAndDeathFade()
        {
            var bar = new BossHealthBarModel(300);
            Assert.IsFalse(bar.Visible);
            bar.Show();
            bar.SetHealth(40);
            Assert.IsTrue(bar.Visible);
            bar.Hide();
            Assert.IsFalse(bar.Visible);
            bar.Show();
            bar.Reset();
            Assert.IsFalse(bar.Visible);
            Assert.AreEqual(300, bar.Current);
        }

        [Test]
        public void BossBar_MaximumReadAfterItWasMade_FillFollowsTheRealHealth()
        {
            var bar = new BossHealthBarModel(1); // made before the boss had its health
            bar.SetHealth(300, 300);
            Assert.AreEqual(200, bar.FillPx);
            bar.SetHealth(150, 300);
            Assert.AreEqual(300, bar.Max);
            Assert.AreEqual(100, bar.FillPx);
        }

        // ---------- animation: the Heavy (AUD-06 fix) ----------

        private const double T = 10.0;
        private static readonly GatekeeperClipLengths LENGTHS = new GatekeeperClipLengths
        {
            Idle = 0.66, Walk = 0.5, Backstep = 0.125, Block = 0.125, Slash = 0.25, Thrust = 0.25, Heavy = 0.25, Darts = 0.3,
            Stagger = 0.375, DartsFrames = 3, Hold = 0.25, HeavyImpact = 0.3,
        };

        private static GatekeeperPose Pose(double now, GatekeeperHit kind, double staggerStart = double.NegativeInfinity,
            double staggerSeconds = 0.0, double heavyDodgedAt = double.NegativeInfinity) =>
            GatekeeperAnimationModel.Evaluate(now, new[] { new GatekeeperAttackWindow(T - 1.1, T, kind) }, staggerStart,
                staggerStart + staggerSeconds, double.NegativeInfinity, double.NegativeInfinity, 0.2, null, false,
                new LoopClock(11, 0.15f), LENGTHS, heavyDodgedAt);

        [Test]
        public void Heavy_LooksLikeTheOtherBlowsUntilT_ThenPlaysItsOwnClip()
        {
            foreach (double before in new[] { 1.0, 0.5, 0.25, 0.1, 0.01 })
            {
                GatekeeperPose heavy = Pose(T - before, GatekeeperHit.Heavy);
                GatekeeperPose slash = Pose(T - before, GatekeeperHit.Slash);
                Assert.AreEqual(GatekeeperAnim.Tell, heavy.State, $"T - {before}");
                Assert.AreEqual(slash.State, heavy.State);
                Assert.AreEqual(slash.Normalized, heavy.Normalized, 1e-6f, "the eye must not tell them apart");
            }
            Assert.AreEqual(GatekeeperAnim.Heavy, Pose(T, GatekeeperHit.Heavy).State);
            Assert.AreEqual(GatekeeperAnim.Slash, Pose(T, GatekeeperHit.Slash).State);
        }

        [Test]
        public void Heavy_ImpactFrameIsHeld_ThenTheBladeIsLifted()
        {
            Assert.AreEqual(0f, Pose(T, GatekeeperHit.Heavy).Normalized);
            Assert.AreEqual(0f, Pose(T + 0.29, GatekeeperHit.Heavy).Normalized, "still the blade in the floor");
            Assert.AreEqual(GatekeeperAnim.Heavy, Pose(T + 0.35, GatekeeperHit.Heavy).State);
            Assert.AreEqual(1f, Pose(T + 0.35, GatekeeperHit.Heavy).Normalized);
        }

        [Test]
        public void Heavy_PerfectDodgeBeforeT_ShowsTheChop_ThenTheStagger()
        {
            double press = T - 0.15;
            GatekeeperPose chop = Pose(press, GatekeeperHit.Heavy, press, 1.0, press);
            Assert.AreEqual(GatekeeperAnim.Heavy, chop.State);
            Assert.AreEqual(0f, chop.Normalized);
            Assert.AreEqual(GatekeeperAnim.Heavy, Pose(press + 0.29, GatekeeperHit.Heavy, press, 1.0, press).State);
            GatekeeperPose stagger = Pose(press + 0.301, GatekeeperHit.Heavy, press, 1.0, press);
            Assert.AreEqual(GatekeeperAnim.Stagger, stagger.State);
            Assert.AreEqual(0f, stagger.Normalized, 0.01f, "the Stagger strip starts from its first frame");
            Assert.AreEqual(GatekeeperAnim.Stagger, Pose(press + 0.99, GatekeeperHit.Heavy, press, 1.0, press).State);
        }

        [Test]
        public void Flinch_FromAnEarlierHit_StillShowsTheStaggerAtOnce()
        {
            double press = T - 0.6;
            Assert.AreEqual(GatekeeperAnim.Stagger, Pose(press, GatekeeperHit.Heavy, press, 0.5).State);
            Assert.AreEqual(GatekeeperAnim.Stagger, Pose(press, GatekeeperHit.Heavy, press, 0.5, press - 8.0).State,
                "an older Heavy dodge does not count");
        }

        // ---------- encounter order ----------

        [Test]
        public void Encounter_DoorToFight_FadeCutFadeThenOneSecond()
        {
            var t = new GatekeeperEncounterTimeline();
            Assert.IsTrue(t.Enter(0.0));
            Assert.AreEqual(EncounterEvent.None, t.Tick(0.2));
            Assert.AreEqual(1f, t.Darkness(0.3), 1e-4f);
            Assert.AreEqual(EncounterEvent.Cut, t.Tick(0.3));
            Assert.AreEqual(EncounterStage.FadeIn, t.Stage);
            Assert.AreEqual(0.5f, t.Darkness(0.45), 1e-4f);
            Assert.AreEqual(EncounterEvent.SettlingStarted, t.Tick(0.6));
            Assert.AreEqual(EncounterStage.Settling, t.Stage);
            Assert.AreEqual(EncounterEvent.None, t.Tick(1.5));
            Assert.AreEqual(EncounterEvent.FightStart, t.Tick(1.6));
            Assert.AreEqual(EncounterStage.Fighting, t.Stage);
        }

        [Test]
        public void Encounter_Death_1_5Seconds_Fade1Second_ThenOver()
        {
            var t = new GatekeeperEncounterTimeline();
            t.Enter(0.0);
            t.Tick(0.3);
            t.Tick(0.6);
            t.Tick(1.6);
            Assert.IsTrue(t.BossDied(10.0));
            Assert.AreEqual(0f, t.Darkness(11.0));
            Assert.AreEqual(EncounterEvent.None, t.Tick(11.5));
            Assert.AreEqual(EncounterStage.DeathFade, t.Stage);
            Assert.AreEqual(0.5f, t.Darkness(12.0), 1e-4f);
            Assert.AreEqual(EncounterEvent.Over, t.Tick(12.5));
            Assert.AreEqual(1f, t.Darkness(13.0));
        }

        [Test]
        public void Encounter_Reset_GoesBackToIdle_EAgainWorks()
        {
            var t = new GatekeeperEncounterTimeline();
            t.Enter(0.0);
            t.Tick(0.3);
            Assert.IsFalse(t.Enter(0.4), "not while it runs");
            t.Reset();
            Assert.AreEqual(EncounterStage.Idle, t.Stage);
            Assert.IsTrue(t.Enter(5.0));
        }
    }
}
