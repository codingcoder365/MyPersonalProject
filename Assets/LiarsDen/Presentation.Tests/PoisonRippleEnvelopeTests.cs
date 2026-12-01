using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PoisonRippleEnvelopeTests
    {
        [Test]
        public void EnvelopeIsBoundedAndGoneBeforeShuffle()
        {
            float peak = 0;
            for (int i = -10; i <= 1000; i++)
            {
                float elapsed = i / 1000f;
                float value = PoisonRippleEnvelope.Opacity(elapsed);
                Assert.That(value, Is.InRange(0, .86f));
                if (elapsed >= PoisonRippleEnvelope.Duration) Assert.That(value, Is.Zero);
                if (value > peak) peak = value;
            }
            Assert.That(peak, Is.GreaterThan(.8f));
            Assert.That(PoisonRippleEnvelope.Opacity(0), Is.Zero);
        }

        [Test]
        public void InvalidTimesCannotLeaveAVisibleMarker()
        {
            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, float.MaxValue })
                Assert.That(PoisonRippleEnvelope.Opacity(invalid), Is.Zero);
        }
    }
}
