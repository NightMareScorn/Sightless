using NUnit.Framework;
using Sightless.Prologue;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 spec C: the Elder keeps 2 u behind the Disciple by its facing, walks only on the ground it can reach (waits at
    /// the nearest point of its stretch: the cart, the houses), appears behind the Disciple when it is more than 12 u away
    /// and that spot is reachable, holds a fixed x, and is pushed back 1.5 u.
    /// </summary>
    public class ElderFollowModelTests
    {
        private const float DT = 1f / 60f;
        private const float EPS = 1e-3f;

        // The yard of the 11/12 map, for a 0.8 u wide Elder: before the cart, the gap between the roofs, after the steps.
        private static readonly Vector2[] YARD = { new Vector2(0.4f, 16.6f), new Vector2(31.4f, 35.6f), new Vector2(53.4f, 196.6f) };

        private static ElderFollowModel Make(float x) => new ElderFollowModel(YARD, PrologueSettings.Default, x);

        private static void Run(ElderFollowModel m, float discipleX, int facing, float seconds)
        {
            for (float t = 0f; t < seconds; t += DT) m.Step(discipleX, facing, DT);
        }

        [Test]
        public void Follow_TwoUnitsBehind_ByFacing()
        {
            ElderFollowModel m = Make(4f);

            Run(m, 10f, 1, 3f);
            Assert.AreEqual(8f, m.X, EPS);
            Run(m, 10f, -1, 3f);
            Assert.AreEqual(12f, m.X, EPS, "behind = on the other side when the Disciple turns");
        }

        [Test]
        public void Follow_WalksAtItsSpeed_NoJump()
        {
            ElderFollowModel m = Make(4f);

            m.Step(12f, 1, 0.5f);

            Assert.AreEqual(4f + PrologueSettings.Default.elderWalkSpeed * 0.5f, m.X, EPS);
        }

        [Test]
        public void DiscipleOnTheCartOrRoof_ElderWaitsAtTheEdgeOfItsStretch()
        {
            ElderFollowModel m = Make(10f);

            Run(m, 24f, 1, 5f); // on roof A: behind it is 22, over the house

            Assert.AreEqual(16.6f, m.X, EPS);
        }

        [Test]
        public void FarAway_SpotBehindReachable_AppearsThereAtOnce()
        {
            ElderFollowModel m = Make(16.6f);

            m.Step(60f, 1, DT);

            Assert.IsTrue(m.Teleported);
            Assert.AreEqual(58f, m.X, EPS);
        }

        [Test]
        public void FarAway_SpotBehindNotReachable_StaysOnItsStretch()
        {
            ElderFollowModel m = Make(16.6f);

            m.Step(45f, 1, DT); // on roof B: 43 is inside house B

            Assert.IsFalse(m.Teleported);
            Assert.AreEqual(16.6f, m.X, EPS);
        }

        [Test]
        public void NotFarEnough_NoTeleport()
        {
            ElderFollowModel m = Make(53.4f);

            m.Step(65f, 1, DT); // 11.6 u away

            Assert.IsFalse(m.Teleported);
        }

        [Test]
        public void Hold_WalksThereAndStays_WhateverTheDiscipleDoes()
        {
            ElderFollowModel m = Make(56f);
            m.Hold(59f);

            Run(m, 70f, 1, 3f);
            Assert.AreEqual(59f, m.X, EPS);
            m.Step(120f, 1, DT);
            Assert.AreEqual(59f, m.X, EPS, "no teleport while holding");
        }

        [Test]
        public void Hold_Running_IsFaster()
        {
            ElderFollowModel walk = Make(150f);
            ElderFollowModel run = Make(150f);
            walk.Hold(157f);
            run.Hold(157f, run: true);

            walk.Step(152f, 1, 0.5f);
            run.Step(152f, 1, 0.5f);

            Assert.Greater(run.X, walk.X);
        }

        [Test]
        public void PushBack_OneAndAHalfToTheLeft_AndStaysThere()
        {
            ElderFollowModel m = Make(157f);
            m.Hold(157f);

            m.PushBack(1.5f);
            Run(m, 152f, 1, 1f);

            Assert.AreEqual(155.5f, m.X, EPS);
        }

        [Test]
        public void Place_MovesAtOnce()
        {
            ElderFollowModel m = Make(4f);
            m.Hold(59f);

            m.Place(157f);
            Run(m, 153f, 1, 1f);

            Assert.AreEqual(157f, m.X, EPS);
        }

        [Test]
        public void Follow_AfterHold_GoesBackBehind()
        {
            ElderFollowModel m = Make(59f);
            m.Hold(59f);

            m.Follow();
            Run(m, 80f, 1, 5f);

            Assert.AreEqual(78f, m.X, EPS);
        }
    }
}
