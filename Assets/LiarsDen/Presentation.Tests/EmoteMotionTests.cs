using NUnit.Framework;
using UnityEngine;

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
                    // A springy pop from about half size; the overshoot stays modest.
                    Assert.That(pose.ScaleX, Is.InRange(.5499f, 1.2f));
                    Assert.That(pose.ScaleY, Is.InRange(.5499f, 1.2f));
                    Assert.That(pose.Launch, Is.InRange(0f, 1f));
                    if (age >= EmoteMotion.LaunchTime) Assert.That(pose.Launch, Is.Zero, "The flight out from the face is brief.");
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
        public void BurstAndSparksAreBriefBoundedDeterministicAndDistinctPerReaction()
        {
            foreach (string id in Ids)
            {
                float peak = 0;
                for (int frame = 0; frame <= 120; frame++)
                {
                    float age = frame / 100f;
                    var burst = EmoteMotion.Burst(id, age);
                    Assert.That(burst.Opacity, Is.InRange(0f, 1f)); Assert.That(burst.Scale, Is.InRange(0f, 1.3f));
                    for (int k = 0; k < EmoteMotion.ParticleCount; k++)
                    {
                        var spark = EmoteMotion.Particle(id, k, age);
                        Assert.That(spark.Opacity, Is.InRange(0f, 1f));
                        Assert.That(Mathf.Abs(spark.X) + Mathf.Abs(spark.Y), Is.LessThan(160f), "Sparks stay beside the sticker.");
                        Assert.That(spark.Y, Is.LessThanOrEqualTo(EmoteMotion.MaxRise), "Sparks never rise into the seat tag.");
                        var again = EmoteMotion.Particle(id, k, age);
                        Assert.That(again.X, Is.EqualTo(spark.X)); Assert.That(again.Y, Is.EqualTo(spark.Y));
                        peak = Mathf.Max(peak, spark.Opacity);
                    }
                }
                Assert.That(peak, Is.GreaterThan(.9f), id + " sparks are actually visible.");
                Assert.That(EmoteMotion.Burst(id, EmoteMotion.BurstLife).Opacity, Is.Zero);
                float done = EmoteMotion.ParticleStart + EmoteMotion.ParticleLife;
                for (int k = 0; k < EmoteMotion.ParticleCount; k++)
                {
                    Assert.That(EmoteMotion.Particle(id, k, done).Opacity, Is.Zero, "Nothing lingers into the readable hold.");
                    Assert.That(EmoteMotion.Particle(id, k, 0).Opacity, Is.Zero);
                }
            }
            // Laughs bubble upward; panic sweat ends up falling below where it started.
            Assert.That(EmoteMotion.Particle("laugh", 2, .6f).Y, Is.GreaterThan(30f));
            Assert.That(EmoteMotion.Particle("panic", 2, .95f).Y, Is.LessThan(EmoteMotion.Particle("panic", 2, .4f).Y));
            foreach (string id in new[] { null, "", "unknown" })
            {
                Assert.That(EmoteMotion.Burst(id, .2f).Opacity, Is.Zero);
                Assert.That(EmoteMotion.Particle(id, 0, .4f).Opacity, Is.Zero);
            }
            Assert.That(EmoteMotion.Particle("gg", -1, .4f).Opacity, Is.Zero);
            Assert.That(EmoteMotion.Particle("gg", EmoteMotion.ParticleCount, .4f).Opacity, Is.Zero);
            Assert.That(EmoteMotion.Particle("gg", 0, float.NaN).Opacity, Is.Zero);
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
