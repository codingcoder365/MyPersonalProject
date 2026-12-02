using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LiarsDen.Presentation.Tests
{
    /// <summary>The felt's "who just played" card in Liar's Deck: public facts only, no stale text, Poker untouched.</summary>
    public sealed class LastMoveCardTests
    {
        GameObject owner;
        Hud hud;
        Transform readout;

        [UnitySetUp]
        public IEnumerator Build()
        {
            owner = new GameObject("Last move test", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)owner.transform;
            var actors = new CharacterView[4];
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = new GameObject("Actor " + i); actor.transform.SetParent(root, false);
                actors[i] = actor.AddComponent<CharacterView>(); actors[i].enabled = false;
            }
            hud = owner.AddComponent<Hud>(); hud.Build(root, actors, null, Vector3.zero);
            foreach (var anchor in owner.GetComponentsInChildren<WorldAnchor>()) anchor.enabled = false;
            readout = root.Find("HUD/World Layer/Table Layer/Table Readout");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Remove()
        {
            if (owner) Object.Destroy(owner);
            yield return null;
        }

        static GameView View(int me = -1)
        {
            var view = new GameView { Me = me, Mode = GameMode.Deck, Phase = Phase.Turn, Turn = 1, Players = new PlayerView[4],
                Deck = new DeckView { Table = Card.Ace, Pile = 0 } };
            string[] emoji = { "🐭", "🦊", "🐷", "🦉" };
            for (int i = 0; i < 4; i++) view.Players[i] = new PlayerView { Pid = i, Alive = true, Participating = true, Name = "Guest" + i, Emoji = emoji[i], Cards = 5 };
            return view;
        }

        Text Line(string name) => readout.Find(name).GetComponent<Text>();

        [UnityTest]
        public IEnumerator BeforeTheFirstPlay_OnlyTheRankChipShows_AndThePlainLinesStayHidden()
        {
            var view = View();
            hud.Render(view);
            var card = hud.LastMove;
            Assert.That(card.gameObject.activeSelf, Is.True);
            Assert.That(card.Header.text, Is.EqualTo("TABLE · ACES"));
            Assert.That(card.HasMove, Is.False, "No one has played yet, so no face or claim.");
            Assert.That(Line("Title").gameObject.activeSelf, Is.False, "The chip replaces the plain title line.");
            Assert.That(Line("Claim").gameObject.activeSelf, Is.False, "The card replaces the plain claim line.");
            var caption = (RectTransform)readout.Find("Deck Composition");
            Assert.That(caption.gameObject.activeSelf, Is.True);
            float chipBottom = ((RectTransform)card.transform).anchoredPosition.y - LastMoveCard.ChipHeight;
            Assert.That(caption.anchoredPosition.y, Is.LessThanOrEqualTo(chipBottom), "The quiet deck fact sits under the chip.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator APlayShowsTheActorsFaceAndPublicCount_ThenTheDeckFactMovesBelowTheCard()
        {
            var view = View();
            view.Hand = new List<Card> { Card.King, Card.Queen, Card.Joker }; // Spectators have none; prove it is never consulted.
            view.Deck.Pile = 2; view.Deck.Last = new LastPlayView { Pid = 2, N = 2 };
            hud.Render(view);
            var card = hud.LastMove;
            Assert.That(card.HasMove, Is.True);
            Assert.That(card.ShownPid, Is.EqualTo(2));
            Assert.That(card.Who.text, Is.EqualTo("Guest2 claims"));
            Assert.That(card.Claim.text, Is.EqualTo("2 × Aces"));
            Assert.That(card.Face.enabled, Is.True);
            Assert.That(card.Face.sprite, Is.SameAs(CastPortrait.For("🐷", "smug")));
            foreach (var text in card.GetComponentsInChildren<Text>(true))
                Assert.That(text.text, Does.Not.Contain("King").And.Not.Contain("Queen").And.Not.Contain("Joker"),
                    "Only the claimed rank and public count appear, never real cards.");
            var caption = (RectTransform)readout.Find("Deck Composition");
            float cardBottom = ((RectTransform)card.transform).anchoredPosition.y - card.VisibleHeight;
            Assert.That(caption.anchoredPosition.y, Is.LessThanOrEqualTo(cardBottom));
            Assert.That(readout.Find("Cards/Pile").GetComponent<Text>().text, Is.EqualTo("2 in pile"), "The pile card stays at the center.");

            view.Deck.Last = new LastPlayView { Pid = 3, N = 1 }; view.Deck.Pile = 3;
            hud.Render(view);
            Assert.That(card.Who.text, Is.EqualTo("Guest3 claims"));
            Assert.That(card.Claim.text, Is.EqualTo("1 × Ace"));
            Assert.That(card.Face.sprite, Is.SameAs(CastPortrait.For("🦉", "smug")));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OwnPlaySaysYou_AndNamesAreEscapedPlainText()
        {
            var view = View(me: 0);
            view.Deck.Last = new LastPlayView { Pid = 0, N = 3 };
            view.Deck.Table = Card.Queen;
            hud.Render(view);
            var card = hud.LastMove;
            Assert.That(card.Who.text, Is.EqualTo("You claim"));
            Assert.That(card.Claim.text, Is.EqualTo("3 × Queens"));
            Assert.That(card.Header.text, Is.EqualTo("TABLE · QUEENS"));

            view.Players[1].Name = "<color=red>Professor Plumage the Magnificent</color>";
            view.Deck.Last = new LastPlayView { Pid = 1, N = 1 };
            hud.Render(view);
            Assert.That(card.Who.supportRichText, Is.False);
            Assert.That(card.Who.text, Does.Not.Contain("<").And.Not.Contain(">"));
            Assert.That(card.Who.text, Does.EndWith(" claims"));
            Assert.That(card.Who.resizeTextForBestFit, Is.True, "Long names shrink to fit instead of spilling off the card.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ANewPlayPops_ButKeepaliveRepaintsDoNot()
        {
            var view = View();
            view.Deck.Last = new LastPlayView { Pid = 1, N = 1 }; view.Deck.Pile = 1;
            hud.Render(view);
            var body = (RectTransform)hud.LastMove.transform.Find("Body");
            yield return null;
            Assert.That(body.localScale.x, Is.EqualTo(1f), "The first card of a round simply appears.");
            view.Deck.Last = new LastPlayView { Pid = 2, N = 2 }; view.Deck.Pile = 3;
            hud.Render(view);
            float peak = 1;
            for (float until = Time.realtimeSinceStartup + .5f; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                peak = Mathf.Max(peak, body.localScale.x);
                hud.Render(view); // Keepalives with the same play arrive every frame on a busy table.
            }
            Assert.That(peak, Is.GreaterThan(1.02f), "A new play gets a small pop.");
            Assert.That(body.localScale.x, Is.EqualTo(1f), "The pop always settles.");
            for (int i = 0; i < 5; i++) { hud.Render(view); yield return null; Assert.That(body.localScale.x, Is.EqualTo(1f)); }
        }

        [UnityTest]
        public IEnumerator RevealHidesTheCard_ShufflingAndPokerUseThePlainLines()
        {
            var view = View();
            view.Deck.Last = new LastPlayView { Pid = 1, N = 2 }; view.Deck.Pile = 2;
            hud.Render(view);
            view.Scene = new LiarsDen.Core.Scene { Kind = SceneKind.DeckReveal };
            hud.Render(view);
            Assert.That(hud.LastMove.gameObject.activeInHierarchy, Is.False, "The physical reveal owns the felt.");
            view.Scene = null;

            view.Deck = null; // Between rounds.
            hud.Render(view);
            Assert.That(hud.LastMove.gameObject.activeSelf, Is.False);
            Assert.That(Line("Title").gameObject.activeSelf, Is.True);
            Assert.That(Line("Title").text, Is.EqualTo("Shuffling…"));

            view.Mode = GameMode.Poker;
            view.Poker = new PokerView { Stage = 0, Board = new List<Card>(), AllIn = -1, Pot = 3 };
            hud.Render(view);
            Assert.That(hud.LastMove.gameObject.activeSelf, Is.False, "Poker keeps its own readout.");
            Assert.That(Line("Title").gameObject.activeSelf, Is.True);
            Assert.That(Line("Claim").gameObject.activeSelf, Is.True);
            Assert.That(Line("Claim").text, Does.StartWith("POT"));
            Assert.That(readout.Find("Deck Composition").gameObject.activeSelf, Is.False);

            view.Mode = GameMode.Deck; view.Poker = null;
            view.Deck = new DeckView { Table = Card.King, Pile = 0 };
            hud.Render(view);
            Assert.That(hud.LastMove.gameObject.activeSelf, Is.True);
            Assert.That(hud.LastMove.HasMove, Is.False, "A new round starts with no stale claim from the last one.");
            Assert.That(hud.LastMove.Header.text, Is.EqualTo("TABLE · KINGS"));
            yield return null;
        }

        [Test]
        public void ClaimTextUsesSingularAndPlural()
        {
            Assert.That(LastMoveCard.ClaimText(Card.King, 1), Is.EqualTo("1 × King"));
            Assert.That(LastMoveCard.ClaimText(Card.Ace, 3), Is.EqualTo("3 × Aces"));
            Assert.That(LastMoveCard.Heading(Card.Queen), Is.EqualTo("TABLE · QUEENS"));
        }
    }
}
