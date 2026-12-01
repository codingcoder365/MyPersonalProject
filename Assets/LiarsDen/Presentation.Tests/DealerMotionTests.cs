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
                    var plan = DealerMotion.Begin(center, to, serial, null);
                    Assert.That(plan.Side, Is.EqualTo(1));
                    Assert.That(plan.Source.x, Is.GreaterThan(center.x), "Both destinations use the same right-side fallback.");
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

        [TestCase(-32f, 1.333333f)]
        [TestCase(0f, 1.777778f)]
        [TestCase(32f, 2.333333f)]
        public void EntryProjectsOutsideLowerRight_AndStaysAboveFelt(float orbit, float aspect)
        {
            var go = new GameObject("Dealer entry projection test");
            try
            {
                var cam = go.AddComponent<Camera>(); cam.aspect = aspect;
                cam.fieldOfView = ScreenFit.VerticalFieldOfView(42, aspect);
                var pivot = new Vector3(0, .9f, .3f);
                var basePosition = new Vector3(0, 2.75f, -4.9f);
                var turn = Quaternion.Euler(0, orbit, 0);
                cam.transform.SetPositionAndRotation(pivot + turn * (basePosition - pivot),
                    turn * Quaternion.LookRotation(pivot - basePosition));
                var center = new Vector3(0, .82f, .2f);
                var left = DealerMotion.Begin(center, new Vector3(-2, .82f, 1), 0, cam);
                var right = DealerMotion.Begin(center, new Vector3(2, .82f, 1), 1, cam);
                var viewport = cam.WorldToViewportPoint(left.Source);
                Assert.That(viewport.x, Is.GreaterThan(1.02f));
                Assert.That(viewport.y, Is.LessThan(-.02f));
                Assert.That(viewport.z, Is.GreaterThan(cam.nearClipPlane));
                Assert.That(left.Source.y, Is.EqualTo(1.04f).Within(.0001f));
                Assert.That(Vector3.Distance(left.Source, center), Is.LessThanOrEqualTo(9));
                Assert.That(left.Side, Is.EqualTo(1));
                Assert.That(right.Source, Is.EqualTo(left.Source), "Target seat does not choose the dealer's entry.");
                Vector3 source = left.Source;
                cam.transform.SetPositionAndRotation(new Vector3(-8, 7, 4), Quaternion.Euler(40, 150, 0));
                Assert.That(left.Source, Is.EqualTo(source), "A plan stores a world anchor, not a live camera projection.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void InvalidOrUnsupportedProjectionUsesBoundedRightFallback()
        {
            var go = new GameObject("Dealer fallback camera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(new Vector3(100, 100, 100), Quaternion.Euler(-80, 0, 0));
                var center = new Vector3(0, .82f, .2f);
                var fallback = DealerMotion.Begin(center, Vector3.left, -1, null);
                var unsuitable = DealerMotion.Begin(center, Vector3.left, -1, cam);
                Assert.That(unsuitable.Source, Is.EqualTo(fallback.Source));
                Assert.That(unsuitable.Side, Is.EqualTo(1));
                Assert.That(unsuitable.Variation, Is.EqualTo(2));
                var invalid = DealerMotion.Begin(new Vector3(float.NaN, 0, 0), Vector3.zero, 0, null);
                Assert.That(float.IsNaN(invalid.Source.x) || float.IsInfinity(invalid.Source.y), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
