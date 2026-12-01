using System.Collections;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class HeldDealRepaintPlayModeTests
    {
        [UnityTest]
        public IEnumerator MovingHolderRepaintPreservesStaggeredDealAndStillReflowsAfterPlay()
        {
            var root = new GameObject("Held deal repaint regression");
            try
            {
                var actor = CharacterView.Create(root.transform, new Vector3(0, 0, 1));
                actor.Setup("🦝");
                actor.enabled = false; // Move the public holder explicitly; no random idle timing.
                actor.PlaceSeat(new Vector3(0, 0, 1), new Vector3(0, 0, 1));
                var tableObject = new GameObject("Cards"); tableObject.transform.SetParent(root.transform);
                var table = tableObject.AddComponent<TableCards>();
                table.Init(new[] { Vector3.forward, Vector3.left, Vector3.back, Vector3.right }, Vector3.zero,
                    new[] { actor, null, null, null });
                var view = new GameView
                {
                    Mode = GameMode.Deck, Phase = Phase.Turn, Turn = 0,
                    Deck = new DeckView { Table = Card.King },
                    Fx = new FxEvent { Kind = FxKind.Deal, N = 1 },
                    Players = new[]
                    {
                        new PlayerView { Pid = 0, Alive = true, Participating = true, Cards = 5 },
                        new PlayerView { Pid = 1, Participating = false },
                        new PlayerView { Pid = 2, Participating = false },
                        new PlayerView { Pid = 3, Participating = false }
                    }
                };
                table.Render(view);
                var fan = tableObject.GetComponentsInChildren<SpriteRenderer>()
                    .Where(x => x.name == "Seat 0 card").ToArray();
                Assert.That(fan.Length, Is.EqualTo(5));
                actor.PlaceSeat(new Vector3(.2f, .03f, 1), new Vector3(0, 0, 1));
                view.Version++;
                table.Render(view); // Same public deal; only the holder moved between snapshots.
                foreach (var card in fan)
                    Assert.That(card.color.a, Is.Zero, "A metadata repaint must not expose cards still queued at the pile.");

                float age = 0;
                while (age < .20f)
                {
                    yield return null;
                    age += Mathf.Min(Time.unscaledDeltaTime, .05f);
                    table.Render(view);
                    Assert.That(fan[4].color.a, Is.Zero, "The fifth card keeps its own stagger while the hand moves.");
                }
                while (age < 1.1f)
                {
                    yield return null;
                    age += Mathf.Min(Time.unscaledDeltaTime, .05f);
                    table.Render(view);
                }
                foreach (var card in fan)
                {
                    Assert.That(card.color.a, Is.EqualTo(1).Within(.001f));
                    Assert.That(card.sprite, Is.SameAs(CardArtwork.Back));
                    Assert.That(Vector3.Distance(card.transform.position, actor.HandPosition), Is.LessThan(.3f));
                }
                Vector3 oldFirst = fan[0].transform.position;
                view.Players[0].Cards = 3;
                view.Deck.Pile = 2;
                view.Deck.Last = new LastPlayView { Pid = 0, N = 2 };
                view.Fx = new FxEvent { Kind = FxKind.Card, N = 2 };
                table.Render(view);
                Assert.That(fan.Count(x => x.gameObject.activeSelf), Is.EqualTo(3));
                Assert.That(Vector3.Distance(fan[0].transform.position, oldFirst), Is.LessThan(.001f),
                    "A real hand-count change starts a smooth reflow from the current pose.");
                age = 0;
                while (age < .4f) { yield return null; age += Mathf.Min(Time.unscaledDeltaTime, .05f); }
                Assert.That(Vector3.Distance(fan[0].transform.position, oldFirst), Is.GreaterThan(.04f));
                table.Clear();
                Assert.That(tableObject.GetComponentsInChildren<SpriteRenderer>().Length, Is.Zero);
            }
            finally { Object.Destroy(root); }
            yield return null;
        }
    }
}
