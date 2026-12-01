using NUnit.Framework;

namespace LiarsDen.Presentation.Tests
{
    public sealed class EmoteMotionTests
    {
        static readonly string[] Ids = { "laugh", "suspect", "panic", "gg", "taunt", "cheers" };

        [Test]
        public void AllSixGesturesAreDistinctBoundedAndSettleBeforeTheirExit()
        {
            for (int id = 0; id < Ids.Length; id++)
            {
                for (int frame = 0; frame <= 250; frame++)
                {
                    float age = frame / 100f;
                    var pose = EmoteMotion.Evaluate(Ids[id], age);
                    Assert.That(pose.ScaleX, Is.InRange(.7799f, 1.15f));
                    Assert.That(pose.ScaleY, Is.InRange(.7799f, 1.15f));
                    Assert.That(pose.OffsetX, Is.InRange(-12f, 12f));
                    Assert.That(pose.OffsetY, Is.InRange(-12f, 12f));
                    Assert.That(pose.RollDegrees, Is.InRange(-10f, 10f));
                    Assert.That(pose.Opacity, Is.InRange(0f, 1f));
                    if (age >= 1.1f && age <= EmoteMotion.Duration - .30f)
                    {
                        Assert.That(pose.ScaleX, Is.EqualTo(1));Assert.That(pose.ScaleY, Is.EqualTo(1));
                        Assert.That(pose.OffsetX, Is.Zero);Assert.That(pose.OffsetY, Is.Zero);Assert.That(pose.RollDegrees, Is.Zero);
                    }
                }
                Assert.That(EmoteMotion.Evaluate(Ids[id], 1.2f).Opacity, Is.EqualTo(1), "Each gesture settles into a readable hold.");
                Assert.That(EmoteMotion.Evaluate(Ids[id], EmoteMotion.Duration).Opacity, Is.Zero);
                for (int other = 0; other < id; other++)
                {
                    var a = EmoteMotion.Evaluate(Ids[id], .35f);
                    var b = EmoteMotion.Evaluate(Ids[other], .35f);
                    float difference = System.Math.Abs(a.OffsetX - b.OffsetX) + System.Math.Abs(a.OffsetY - b.OffsetY)
                        + System.Math.Abs(a.RollDegrees - b.RollDegrees);
                    Assert.That(difference, Is.GreaterThan(.1f), "Reactions use distinct gestures, not the same bob.");
                }
            }
        }

        [Test]
        public void FinalFadeRisesGentlyWithoutRestartingTheGesture()
        {
            foreach (string id in Ids)
            {
                float previousY = 0, previousOpacity = 1;
                for (int sample = 0; sample < 30; sample++)
                {
                    var pose = EmoteMotion.Evaluate(id, EmoteMotion.Duration - .30f + sample / 100f);
                    Assert.That(pose.ScaleX, Is.EqualTo(1)); Assert.That(pose.ScaleY, Is.EqualTo(1));
                    Assert.That(pose.OffsetX, Is.Zero); Assert.That(pose.RollDegrees, Is.Zero);
                    Assert.That(pose.OffsetY, Is.InRange(previousY - .0001f, 8.0001f));
                    Assert.That(pose.Opacity, Is.InRange(0, previousOpacity + .0001f));
                    previousY = pose.OffsetY; previousOpacity = pose.Opacity;
                }
                Assert.That(previousY, Is.GreaterThan(7.9f));
                Assert.That(EmoteMotion.Evaluate(id, EmoteMotion.Duration).Opacity, Is.Zero);
            }
        }

        [Test]
        public void UnknownExpiredOrInvalidTimeCannotProduceVisibleOrNonFiniteMotion()
        {
            foreach (string id in new[] { null, "", "unknown", "<b>laugh</b>" })
                Assert.That(EmoteMotion.Evaluate(id, .35f).Opacity, Is.Zero);
            foreach (string id in Ids)
                foreach (float age in new[] { -.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity, 4f })
                {
                    var pose = EmoteMotion.Evaluate(id, age);
                    Assert.That(pose.Opacity, Is.Zero);
                    foreach (float value in new[] { pose.ScaleX, pose.ScaleY, pose.OffsetX, pose.OffsetY, pose.RollDegrees })
                        Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False);
                }
        }
    }
}
