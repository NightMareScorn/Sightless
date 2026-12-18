using NUnit.Framework;
using Sightless.Audio;

namespace Sightless.Tests.Audio
{
    /// <summary>AUD-04 section 2 (GDD 3.5): 700 Hz in 0.03 s, held, open again over the last 0.1 s of 0.3 s.</summary>
    public sealed class HitMuffleEnvelopeTests
    {
        private static HitMuffleEnvelope New() => new HitMuffleEnvelope(HitMuffleSettings.Default);

        [Test]
        public void BeforeAnyHit_IsOpen()
        {
            Assert.AreEqual(22000f, New().CutoffAt(5.0), 1e-3f);
            Assert.IsFalse(New().IsActive(5.0));
        }

        [Test]
        public void Drops_ToSevenHundred_InThirtyMilliseconds()
        {
            HitMuffleEnvelope e = New();
            e.Trigger(10.0);
            Assert.AreEqual(22000f, e.CutoffAt(10.0), 1e-2f);
            float mid = e.CutoffAt(10.015);
            Assert.That(mid, Is.LessThan(22000f).And.GreaterThan(700f));
            Assert.AreEqual(UnityEngine.Mathf.Sqrt(22000f * 700f), mid, 5f, "halfway in octaves");
            Assert.AreEqual(700f, e.CutoffAt(10.03), 1e-2f);
        }

        [Test]
        public void Holds_AtSevenHundred_UntilTheLastTenthOfASecond()
        {
            HitMuffleEnvelope e = New();
            e.Trigger(0.0);
            foreach (double t in new[] { 0.03, 0.08, 0.15, 0.199 }) Assert.AreEqual(700f, e.CutoffAt(t), 1e-2f, $"t={t}");
        }

        [Test]
        public void Returns_ToOpen_OverTheLastTenth()
        {
            HitMuffleEnvelope e = New();
            e.Trigger(0.0);
            Assert.AreEqual(700f, e.CutoffAt(0.2), 1e-2f);
            float mid = e.CutoffAt(0.25);
            Assert.That(mid, Is.GreaterThan(700f).And.LessThan(22000f));
            Assert.AreEqual(22000f, e.CutoffAt(0.3), 1e-2f);
            Assert.AreEqual(22000f, e.CutoffAt(1.0), 1e-2f);
            Assert.IsFalse(e.IsActive(0.301));
            Assert.IsTrue(e.IsActive(0.299));
        }

        [Test]
        public void ANewHit_RestartsTheEnvelope_FromTheCurrentCutoff()
        {
            HitMuffleEnvelope e = New();
            e.Trigger(0.0);
            float before = e.CutoffAt(0.25); // releasing
            e.Trigger(0.25);
            Assert.AreEqual(before, e.CutoffAt(0.25), 1f, "no jump at the restart");
            Assert.AreEqual(700f, e.CutoffAt(0.28), 1e-2f, "dropped again in 0.03 s");
            Assert.AreEqual(700f, e.CutoffAt(0.45), 1e-2f, "holds for a full 0.3 s from the new hit, minus the release");
            Assert.AreEqual(22000f, e.CutoffAt(0.55), 1e-2f);
        }

        [Test]
        public void Clear_OpensAtOnce()
        {
            HitMuffleEnvelope e = New();
            e.Trigger(0.0);
            e.Clear();
            Assert.AreEqual(22000f, e.CutoffAt(0.1), 1e-3f);
        }
    }
}
