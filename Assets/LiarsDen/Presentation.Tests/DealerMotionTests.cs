using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerMotionTests
    {
        [Test]
        public void VariantsHaveExactEndpointsAndRestrainedContinuousPaths_WithContactBeforeSlide()
        {
            var center = new Vector3(.2f, .82f, .15f);
            var from = new Vector3(-.65f, .82f, -.95f);
            foreach (int side in new[] { -1, 1 })
            {
                var to = center + new Vector3(side * 1.5f, 0, .2f);
                var variants = new HashSet<int>();
                var midpoints = new List<Vector3>();
                for (int serial = 0; serial < 3; serial++)
                {
                    var plan = DealerMotion.Begin(center, to, serial);
                    Assert.That(plan.Side, Is.EqualTo(side));
                    Assert.That(Mathf.Sign(plan.Source.x - center.x), Is.EqualTo(side));
                    variants.Add(plan.Variation);
                    Assert.That(DealerMotion.Path(from, to, -.1f, plan), Is.EqualTo(from));
                    Assert.That(DealerMotion.Path(from, to, 1.1f, plan), Is.EqualTo(to));
                    Assert.That(Vector3.Distance(DealerMotion.Path(from, to, .001f, plan), from), Is.LessThan(.001f));
                    Assert.That(Vector3.Distance(DealerMotion.Path(from, to, .999f, plan), to), Is.LessThan(.001f));
                    Vector3 previous = from;
                    for (int frame = 0; frame <= 100; frame++)
                    {
                        float t = frame / 100f;
                        var point = DealerMotion.Path(from, to, t, plan);
                        var direct = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t));
                        Assert.That(Vector3.Distance(point, direct), Is.LessThan(.1f), "Variations stay close to the serving path.");
                        Assert.That(point.y - direct.y, Is.InRange(-.00001f, .07f), "The tray must not dive into the felt or bounce high.");
                        Assert.That(Vector3.Distance(point, previous), Is.LessThan(.06f), "A variant cannot contain a teleport or branch discontinuity.");
                        previous = point;
                    }
                    midpoints.Add(DealerMotion.Path(from, to, .5f, plan));
                    Assert.That(DealerMotion.Path(from, to, DealerMotion.TrayProgress(.2f), plan), Is.EqualTo(from), "The hand reaches the stationary tray first.");
                    Assert.That(DealerMotion.Path(from, to, DealerMotion.TrayProgress(.8f), plan), Is.EqualTo(to), "The tray is stationary before the hand withdraws.");
                }
                Assert.That(variants.Count, Is.EqualTo(3));
                for (int a = 0; a < midpoints.Count; a++)
                    for (int b = a + 1; b < midpoints.Count; b++)
                        Assert.That(Vector3.Distance(midpoints[a], midpoints[b]), Is.GreaterThan(.01f), "Successive activities need distinct paths, not one repeated sweep.");
            }
        }
    }
}
