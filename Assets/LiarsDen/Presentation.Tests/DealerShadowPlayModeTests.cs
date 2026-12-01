using System.Collections;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class DealerShadowPlayModeTests
    {
        static GameView Deal(int n) => new GameView { Mode = GameMode.Deck, Phase = Phase.Turn,
            Deck = new DeckView(), Fx = new FxEvent { Kind = FxKind.Deal, N = n } };

        [UnityTest]
        public IEnumerator ShadowIsBriefBehindActorsAndOwnsNoGameplayObjects()
        {
            var owner = new GameObject("Dealer shadow test owner");
            try
            {
                var effect = DealerShadow.Create(owner.transform);
                effect.Apply(new GameView()); effect.Apply(Deal(1));
                Assert.That(effect.Playing, Is.True);
                yield return new WaitForSecondsRealtime(.36f);
                var surfaces = effect.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(surfaces.Length, Is.EqualTo(3));
                foreach (var surface in surfaces)
                {
                    Assert.That(surface.enabled, Is.True);
                    Assert.That(surface.sortingOrder, Is.LessThan(0));
                    Assert.That(surface.color.a, Is.InRange(.001f, .44f));
                    Assert.That(surface.color.r + surface.color.g + surface.color.b, Is.Zero);
                }
                Assert.That(effect.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(effect.GetComponentsInChildren<Light>(true), Is.Empty);
                Assert.That(effect.GetComponentsInChildren<Canvas>(true), Is.Empty);
                float progress = effect.Progress;
                effect.Apply(Deal(1));
                Assert.That(effect.Progress, Is.EqualTo(progress));
                yield return new WaitForSecondsRealtime(DealerShadow.Duration);
                Assert.That(effect.Playing, Is.False);
                foreach (var surface in surfaces) Assert.That(surface.enabled, Is.False);
            }
            finally { Object.Destroy(owner); }
        }

        [UnityTest]
        public IEnumerator FocusMenuDisableAndDestroyCancelWithoutReplayOrSpriteDestruction()
        {
            var owner = new GameObject("Dealer shadow cancellation owner");
            try
            {
                var effect = DealerShadow.Create(owner.transform);
                effect.Apply(Deal(7)); Assert.That(effect.Playing, Is.False);
                effect.Apply(Deal(8)); Assert.That(effect.Playing, Is.True);
                var surfaces = effect.GetComponentsInChildren<SpriteRenderer>(true);
                var sprite = surfaces[0].sprite;
                var cachedSprite = DirectionalCharacterArt.Frame("Devil", 0);
                Assert.That(sprite, Is.Not.SameAs(cachedSprite), "The feathered shadow owns its full-rectangle sprite geometry.");
                Assert.That(sprite.texture, Is.SameAs(cachedSprite.texture), "The source Devil artwork remains cache-owned.");
                var shader = Resources.Load<Shader>("Shaders/DevilShadow");
                Assert.That(shader, Is.Not.Null, "The shadow shader is a build-included Resources asset.");
                var material = surfaces[0].sharedMaterial;
                bool ownsMaterial = shader && shader.isSupported;
                if (ownsMaterial)
                {
                    Assert.That(material.shader, Is.SameAs(shader));
                    foreach (var surface in surfaces) Assert.That(surface.sharedMaterial, Is.SameAs(material));
                }
                var pull = Deal(9); pull.Scene = new Scene { Kind = SceneKind.Pull, Stage = PullStage.Spin };
                effect.Apply(pull); Assert.That(effect.Playing, Is.False);
                effect.Apply(Deal(10)); Assert.That(effect.Playing, Is.True);
                effect.Clear(); Assert.That(effect.Playing, Is.False);
                effect.Apply(Deal(10)); Assert.That(effect.Playing, Is.False);
                effect.Apply(Deal(11)); Assert.That(effect.Playing, Is.True);
                effect.enabled = false; Assert.That(effect.Playing, Is.False);
                effect.enabled = true; effect.Apply(Deal(11)); Assert.That(effect.Playing, Is.False);
                effect.Apply(null); effect.Apply(new GameView()); effect.Apply(Deal(1));
                Assert.That(effect.Playing, Is.True);
                if (ownsMaterial)
                    foreach (var surface in surfaces) Assert.That(surface.sharedMaterial, Is.SameAs(material), "Replay reuses one owned material.");
                Object.Destroy(effect);
                yield return null;
                yield return null;
                Assert.That(owner.GetComponentsInChildren<SpriteRenderer>(true), Is.Empty);
                Assert.That(sprite == null, Is.True, "The shadow releases its owned sprite geometry.");
                Assert.That(cachedSprite != null, Is.True, "The cache still owns the original Devil sprite.");
                Assert.That(cachedSprite.texture != null, Is.True, "Destroying the shadow never destroys character art.");
                if (ownsMaterial) Assert.That(material == null, Is.True, "Destroying the effect releases its owned material.");
            }
            finally { Object.Destroy(owner); }
        }
    }
}
