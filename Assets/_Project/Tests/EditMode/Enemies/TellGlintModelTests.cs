using NUnit.Framework;
using Sightless.Enemies;
using UnityEngine;

namespace Sightless.Tests.Enemies
{
    /// <summary>
    /// DEV-27: the Tell glint model. Shown whole on the first frame after its moment, then shrinking to half size and fading
    /// out, gone 0.2 s after its moment; a second trigger starts it again; the same for every attack (no input says which).
    /// </summary>
    public class TellGlintModelTests
    {
        private const double SECONDS = 0.2;
        private const float END_SCALE = 0.5f;
        private const double GLINT = 20.0;
        private const double FRAME = 1.0 / 60.0;
        private const float EPS = 1e-4f;

        private static TellGlintModel Model() => new TellGlintModel(SECONDS, END_SCALE);

        [Test]
        public void BeforeAnyTrigger_Hidden()
        {
            Assert.IsFalse(Model().Evaluate(GLINT).Visible);
        }

        [Test]
        public void FirstFrame_IsWhole_EvenWhenTheFrameIsLate()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            GlintPose p = m.Evaluate(GLINT + 0.9 * FRAME);
            Assert.IsTrue(p.Visible);
            Assert.AreEqual(1f, p.Scale, EPS);
            Assert.AreEqual(1f, p.Alpha, EPS);
        }

        [Test]
        public void ThenShrinksAndFades_Linearly()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            m.Evaluate(GLINT);
            GlintPose half = m.Evaluate(GLINT + SECONDS / 2);
            Assert.IsTrue(half.Visible);
            Assert.AreEqual(0.75f, half.Scale, EPS);
            Assert.AreEqual(0.5f, half.Alpha, EPS);
            GlintPose late = m.Evaluate(GLINT + SECONDS - 0.001);
            Assert.Less(late.Alpha, 0.01f);
            Assert.AreEqual(END_SCALE, late.Scale, 0.01f);
        }

        [Test]
        public void GoneAtItsMomentPlusPointTwoSeconds()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            m.Evaluate(GLINT);
            Assert.IsFalse(m.Evaluate(GLINT + SECONDS).Visible);
            Assert.IsFalse(m.Evaluate(GLINT + 1.0).Visible);
        }

        [Test]
        public void TriggerAnnouncedAfterItsWholeLength_ShowsNothing()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            Assert.IsFalse(m.Evaluate(GLINT + SECONDS + FRAME).Visible, "a hitch longer than the glint");
        }

        [Test]
        public void TwoTriggers_OfACombo_GiveTwoWholeGlints()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            Assert.AreEqual(1f, m.Evaluate(GLINT).Alpha, EPS);
            Assert.IsFalse(m.Evaluate(GLINT + 0.3).Visible);
            m.Trigger(GLINT + 0.5);
            GlintPose second = m.Evaluate(GLINT + 0.5 + FRAME / 2);
            Assert.IsTrue(second.Visible);
            Assert.AreEqual(1f, second.Alpha, EPS);
            Assert.AreEqual(1f, second.Scale, EPS);
        }

        [Test]
        public void Reset_HidesIt()
        {
            TellGlintModel m = Model();
            m.Trigger(GLINT);
            m.Reset();
            Assert.IsFalse(m.Evaluate(GLINT + 0.01).Visible);
        }

        [Test]
        public void SameMoment_SamePoses_WhateverTheAttack()
        {
            // The model takes nothing but the moment: Saber, Spear and Darts glints at the same offset from T look the same.
            TellGlintModel saber = Model(), spear = Model(), darts = Model();
            foreach (TellGlintModel m in new[] { saber, spear, darts }) m.Trigger(GLINT);
            for (double t = GLINT; t < GLINT + SECONDS + 0.05; t += FRAME)
            {
                GlintPose a = saber.Evaluate(t), b = spear.Evaluate(t), c = darts.Evaluate(t);
                Assert.AreEqual(a.ToString(), b.ToString());
                Assert.AreEqual(a.ToString(), c.ToString());
            }
        }

        [Test]
        public void Position_IsCentredAboveTheBodyTop()
        {
            Vector3 p = EnemyTellGlint.GlintPosition(new Vector2(3f, 10f), 1.8f, 0.3f);
            Assert.AreEqual(3f, p.x, EPS);
            Assert.AreEqual(12.1f, p.y, EPS);
        }
    }
}
