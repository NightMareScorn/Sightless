using System.Collections.Generic;
using NUnit.Framework;
using Sightless.Core;
using Sightless.Enemies;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// ART-05: <see cref="EnemyAnimationModel"/> follows the combat timing. Tell starts at Tell 1 and ends where the attack
    /// strip starts; a struck attack shows frame 0 at T; a thrown one (Dart) releases at Tell 2 with frame 1 at T; Stagger,
    /// Opening and Hurt windows come from the code; a clip longer than its window is sped up, a shorter one holds.
    /// Times are the Prologue's (lead 1.5 s) and the attack assets' Tell 2 offsets (Saber 0.25, Dart 0.112).
    /// </summary>
    public class EnemyAnimationModelTests
    {
        private const double T = 10.0;
        private const double LEAD = 1.5;
        private const double DART_TELL2 = 0.112;
        private static readonly double NEG = double.NegativeInfinity;

        // Clip lengths as built: idle 4f@6, walk 6f@10, attack 3f@12, recovery 2f@8, hurt 2f@10, stagger 3f@8.
        private static EnemyClipLengths Clips() => new EnemyClipLengths
        {
            Idle = 4 / 6.0, Walk = 6 / 10.0, Attack = 3 / 12.0, Recovery = 2 / 8.0, Hurt = 2 / 10.0, Stagger = 3 / 8.0,
            AttackFrames = 3,
        };

        private static EnemyPose At(double now, AttackWindow w, double staggerStart = double.NegativeInfinity,
            double staggerEnd = double.NegativeInfinity, double openingEnd = double.NegativeInfinity,
            double hurtAt = double.NegativeInfinity) =>
            EnemyAnimationModel.Evaluate(now, new List<AttackWindow> { w }, null, staggerStart, staggerEnd, openingEnd,
                hurtAt, false, 0.0, Clips());

        private static AttackWindow Struck() => new AttackWindow(T - LEAD, T, T);
        private static AttackWindow Thrown() => new AttackWindow(T - LEAD, T - DART_TELL2, T);

        [Test]
        public void Evaluate_BeforeTell1_IsIdle()
        {
            Assert.AreEqual(EnemyAnim.Idle, At(T - LEAD - 0.001, Struck()).State);
        }

        [Test]
        public void Evaluate_AtTell1_StartsTellOnFrameZero()
        {
            EnemyPose p = At(T - LEAD, Struck());
            Assert.AreEqual(EnemyAnim.Tell, p.State);
            Assert.AreEqual(0f, p.Normalized, 1e-6f);
        }

        [Test]
        public void Evaluate_Tell_IsStretchedOverTheWindUp()
        {
            EnemyPose half = At(T - LEAD * 0.5, Struck());
            Assert.AreEqual(EnemyAnim.Tell, half.State);
            Assert.AreEqual(0.5f, half.Normalized, 1e-4f);
            Assert.AreEqual(EnemyAnim.Tell, At(T - 0.001, Struck()).State);
        }

        [Test]
        public void Evaluate_StruckAttack_ShowsFrameZeroAtT()
        {
            EnemyPose p = At(T, Struck());
            Assert.AreEqual(EnemyAnim.Attack, p.State);
            Assert.AreEqual(0f, p.Normalized, 1e-6f);
            Assert.AreEqual(EnemyAnim.Attack, At(T + 3 / 12.0 - 0.001, Struck()).State);
        }

        [Test]
        public void Evaluate_ThrownAttack_ReleasesAtTell2AndShowsFrameOneAtT()
        {
            EnemyPose release = At(T - DART_TELL2, Thrown());
            Assert.AreEqual(EnemyAnim.Attack, release.State);
            Assert.AreEqual(0f, release.Normalized, 1e-6f);
            EnemyPose atT = At(T, Thrown());
            Assert.AreEqual(EnemyAnim.Attack, atT.State);
            Assert.AreEqual(1f / 3f, atT.Normalized, 1e-4f); // frame 1 of 3 begins exactly at T
            Assert.AreEqual(EnemyAnim.Tell, At(T - DART_TELL2 - 0.001, Thrown()).State);
        }

        [Test]
        public void Evaluate_AfterAttack_RecoveryThenIdle()
        {
            double end = T + 3 / 12.0;
            Assert.AreEqual(EnemyAnim.Recovery, At(end, Struck()).State);
            Assert.AreEqual(EnemyAnim.Idle, At(end + 2 / 8.0 + 0.001, Struck()).State);
        }

        [Test]
        public void Evaluate_Opening_HoldsRecoveryLastFrameToItsEnd()
        {
            double openingEnd = T + 0.6;
            EnemyPose late = At(T + 0.55, Struck(), openingEnd: openingEnd);
            Assert.AreEqual(EnemyAnim.Recovery, late.State);
            Assert.AreEqual(1f, late.Normalized, 1e-6f);
            Assert.AreEqual(EnemyAnim.Idle, At(openingEnd + 0.001, Struck(), openingEnd: openingEnd).State);
        }

        [Test]
        public void Evaluate_Stagger_OverridesAttackAndHoldsLastFrame()
        {
            EnemyPose early = At(T + 0.05, Struck(), T - 0.02, T + 0.98);
            Assert.AreEqual(EnemyAnim.Stagger, early.State);
            EnemyPose late = At(T + 0.9, Struck(), T - 0.02, T + 0.98);
            Assert.AreEqual(EnemyAnim.Stagger, late.State);
            Assert.AreEqual(1f, late.Normalized, 1e-6f);
        }

        [Test]
        public void Evaluate_ShortStagger_SpeedsTheClipUpToFit()
        {
            // A 0.2 s Stagger is shorter than the 0.375 s clip: the clip ends with the window.
            EnemyPose p = At(T + 0.1, Struck(), T, T + 0.2);
            Assert.AreEqual(0.5f, p.Normalized, 1e-4f);
        }

        [Test]
        public void Evaluate_Hurt_PlaysOnceThenGivesBackTheStagger()
        {
            Assert.AreEqual(EnemyAnim.Hurt, At(T + 0.5, Struck(), T, T + 1.0, hurtAt: T + 0.45).State);
            Assert.AreEqual(EnemyAnim.Stagger, At(T + 0.7, Struck(), T, T + 1.0, hurtAt: T + 0.45).State);
        }

        [Test]
        public void Evaluate_ComboSecondHit_HoldsWindUpBetweenHits()
        {
            // Saber combo: hits at T and T + 0.5, one Tell 1 at T − 1.5 for both.
            var hits = new List<AttackWindow> { Struck(), new AttackWindow(T - LEAD, T + 0.5, T + 0.5) };
            EnemyPose between = EnemyAnimationModel.Evaluate(T + 0.3, hits, null, NEG, NEG, NEG, NEG, false, 0.0, Clips());
            Assert.AreEqual(EnemyAnim.Tell, between.State);
            EnemyPose second = EnemyAnimationModel.Evaluate(T + 0.5, hits, null, NEG, NEG, NEG, NEG, false, 0.0, Clips());
            Assert.AreEqual(EnemyAnim.Attack, second.State);
            Assert.AreEqual(0f, second.Normalized, 1e-6f);
        }

        [Test]
        public void Evaluate_Tell1Preview_ShowsTellWithoutAttack()
        {
            var preview = new AttackWindow(T - LEAD, T, T);
            EnemyPose p = EnemyAnimationModel.Evaluate(T - 0.5, new List<AttackWindow>(), preview, NEG, NEG, NEG, NEG, false,
                0.0, Clips());
            Assert.AreEqual(EnemyAnim.Tell, p.State);
            EnemyPose after = EnemyAnimationModel.Evaluate(T + 0.01, new List<AttackWindow>(), preview, NEG, NEG, NEG, NEG,
                false, 0.0, Clips());
            Assert.AreEqual(EnemyAnim.Idle, after.State);
        }

        [Test]
        public void Evaluate_Moving_Walks()
        {
            EnemyPose p = EnemyAnimationModel.Evaluate(1.0, new List<AttackWindow>(), null, NEG, NEG, NEG, NEG, true, 0.7,
                Clips());
            Assert.AreEqual(EnemyAnim.Walk, p.State);
            Assert.AreEqual(0.5f, p.Normalized, 1e-4f); // 0.3 s into a 0.6 s loop
        }
    
        /// <summary>
        /// ART-05 playtest: the Saber's entrance moves it on the game clock, in ~10.7 ms dsp steps, faster frames between.
        /// Driven as EnemyAnimationDriver does (LocomotionTracker on the game clock, LoopClock), it shows Walk on every frame
        /// and the walk frames keep running from the first step (no restart at frame 0).
        /// </summary>
        [Test]
        public void DspSteppedEntrance_WalkEveryFrame_FramesKeepRunning()
        {
            const double dspStep = 512.0 / 48000.0, frame = 0.004, hold = 0.15;
            const float speed = 6f, fromX = 80f;
            var walk = new LocomotionTracker(hold, 0.01f, 1f);
            var loops = new LoopClock(8, hold);
            var none = new List<AttackWindow>();
            walk.Reset(0.0, fromX);
            double walkStart = double.NaN;
            int checkedFrames = 0;

            for (double t = frame; t < 1.0; t += frame)
            {
                double now = System.Math.Floor(t / dspStep) * dspStep;
                bool moving = walk.Sample(now, fromX - speed * (float)now);
                EnemyPose pose = EnemyAnimationModel.Evaluate(now, none, null, NEG, NEG, NEG, NEG, moving, loops, Clips());
                if (now < dspStep) continue;
                if (double.IsNaN(walkStart)) walkStart = now;
                checkedFrames++;

                Assert.AreEqual(EnemyAnim.Walk, pose.State, $"t {t:0.000}");
                Assert.AreEqual(EnemyAnimationModel.Loop(now - walkStart, Clips().Walk), pose.Normalized, 1e-5,
                    $"t {t:0.000}: walk phase from the first step");
            }
            Assert.Greater(checkedFrames, 200);
        }
    }
}
