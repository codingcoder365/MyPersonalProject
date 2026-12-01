using System;
using System.Collections;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerPresencePlayModeTests
    {
        [UnityTest]
        public IEnumerator ServiceShadowKeepsItsOriginWhileHandCrosses_ThenRetires()
        {
            var owner = new GameObject("Dealer presence test owner");
            try
            {
                var effect = DealerShadow.Create(owner.transform);
                var source = new DealerPresence { Active = true, Weight = 1, Side = -1, Variation = 0,
                    Position = new Vector3(-2.4f, 1f, 1.4f), Hand = new Vector3(-1f, 1f, .5f) };
                effect.ServiceSource = () => source;
                // A public pull suppresses the deal flourish, but the visible serving hand still casts a shadow.
                var view = new GameView { Mode = GameMode.Deck, Phase = Phase.Busy,
                    Scene = new LiarsDen.Core.Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin, Pid = 0 } };
                effect.Apply(view);
                yield return Until(() => effect.FollowingService && effect.ServiceWeight > .5f, "service shadow should follow the active hand during a public pull");
                Assert.That(effect.ServiceSide, Is.EqualTo(-1));
                var wallBefore = effect.WallPosition;
                float leanBefore = effect.LeanDegrees;
                source.Hand = new Vector3(1f, 1.2f, .35f); // The same reach crosses the table center.
                for (int frame = 0; frame < 12; frame++)
                {
                    yield return null;
                    Assert.That(effect.ServiceSide, Is.EqualTo(-1), "Crossing cannot move the dealer's origin to the opposite side.");
                    Assert.That(float.IsNaN(effect.LeanDegrees), Is.False);
                    Assert.That(effect.WallPosition.x, Is.InRange(-2.1f, -.01f), "The body stays on the latched left side.");
                    Assert.That(Mathf.Abs(effect.LeanDegrees), Is.LessThanOrEqualTo(9.01f), "The body leans; it does not swing like a pendulum.");
                }
                Assert.That(Vector3.Distance(effect.WallPosition, wallBefore) + Mathf.Abs(effect.LeanDegrees - leanBefore), Is.GreaterThan(.01f),
                    "The hand must influence the shadow pose, not merely turn on an unrelated animation.");
                Assert.That(Vector3.Distance(effect.WallPosition, wallBefore), Is.LessThan(.4f), "Hand crossing changes the lean, not the dealer's whole location.");
                source.Active = false; source.Weight = 0;
                yield return null;
                yield return null; // The source is read in LateUpdate.
                Assert.That(effect.FollowingService, Is.False);
                if (effect.ServiceWeight > .001f)
                    Assert.That(effect.ServiceSide, Is.EqualTo(-1), "Retirement keeps the last origin instead of snapping to center.");
                yield return Until(() => effect.ServiceWeight <= .001f && !effect.Playing, "inactive service should finish its short fade");
                foreach (var surface in effect.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.That(surface.enabled, Is.False);
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator ClearSuppressesStaleServiceUntilFreshApply_AndNewServiceCanChangeSide()
        {
            var owner = new GameObject("Dealer service cancellation owner");
            try
            {
                var effect = DealerShadow.Create(owner.transform);
                var source = new DealerPresence { Active = true, Weight = 1, Side = -1, Variation = 1,
                    Position = new Vector3(-2.4f, 1f, 1.4f), Hand = new Vector3(-.7f, 1f, .5f) };
                effect.ServiceSource = () => source;
                var view = new GameView { Mode = GameMode.Deck, Phase = Phase.Turn, Deck = new DeckView() };
                effect.Apply(view);
                yield return Until(() => effect.FollowingService, "first service should become visible");
                effect.Clear();
                for (int frame = 0; frame < 4; frame++)
                {
                    yield return null;
                    Assert.That(effect.FollowingService, Is.False, "A stale active callback cannot resurrect a cleared room.");
                    Assert.That(effect.Playing, Is.False);
                    foreach (var surface in effect.GetComponentsInChildren<SpriteRenderer>(true)) Assert.That(surface.enabled, Is.False);
                }
                source.Side = 1; source.Variation = 2; source.Position = new Vector3(2.4f, 1f, 1.4f);
                source.Hand = new Vector3(.7f, 1f, .5f);
                effect.Apply(view);
                yield return Until(() => effect.FollowingService && effect.ServiceWeight > .5f, "a new explicit public view can arm a new service");
                Assert.That(effect.ServiceSide, Is.EqualTo(1));
                effect.Apply(null);
                yield return null; yield return null;
                Assert.That(effect.FollowingService, Is.False);
                Assert.That(effect.Playing, Is.False);
            }
            finally { Object.Destroy(owner); }
        }

        static IEnumerator Until(Func<bool> ready, string message)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 12;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline), message);
                yield return null;
            }
        }
    }
}
