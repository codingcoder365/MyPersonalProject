using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    /// <summary>Liar's Deck rules (docs/GAME_DESIGN.md "Mode 1") and the 6-chamber revolver.</summary>
    public class DeckRuleTests
    {
        static List<Card> Hand(params Card[] cards) => new List<Card>(cards);

        [Test]
        public void Deal_FiveCardsEach_FromKingsQueensAcesAndTwoJokers()
        {
            var g = TestUtil.Start(GameMode.Deck, 1, 0, 1, out _);
            int k = 0, q = 0, a = 0, j = 0;
            foreach (var p in g.Players)
            {
                Assert.AreEqual(5, p.Hand.Count);
                foreach (var c in p.Hand)
                {
                    if (c == Card.King) k++;
                    else if (c == Card.Queen) q++;
                    else if (c == Card.Ace) a++;
                    else if (c.IsJoker) j++;
                    else Assert.Fail("unexpected card " + c);
                }
            }
            Assert.AreEqual(new[] { 6, 6, 6, 2 }, new[] { k, q, a, j });
            CollectionAssert.Contains(Card.DeckTableCards, g.Deck.Table);
            StringAssert.StartsWith("New round. Everything played is supposedly ", g.Message);
            Assert.AreEqual(FxKind.Deal, g.Fx.Kind);
        }

        [Test]
        public void Play_ClaimsCards_PassesTurnToNextLivingPlayer()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 2, out long now);
            g.Deck.Table = Card.King;
            g.Players[1].Alive = false; // next living player after 0 is seat 2
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(0, 1), now));
            Assert.AreEqual(3, g.Players[0].Hand.Count);
            Assert.AreEqual(0, g.Deck.Last.Pid);
            Assert.AreEqual(2, g.Deck.Last.Cards.Count);
            Assert.AreEqual(2, g.Deck.Pile);
            Assert.AreEqual(2, g.Deck.Claims[0]);
            Assert.AreEqual("P1 played 2 Kings. Allegedly.", g.Message);
            Assert.AreEqual("2 Kings.", g.Bubbles[0].Text);
            Assert.AreEqual(2, g.Turn);
            Assert.AreEqual(Phase.Busy, g.Phase);
            Assert.AreEqual(now + Timing.Act, g.Wait.At);

            var v = GameEngine.View(g, 1);
            Assert.AreEqual(0, v.Deck.Last.Pid);
            Assert.AreEqual(2, v.Deck.Last.N, "the claim count is public, the cards aren't");
        }

        [Test]
        public void Play_OneCard_UsesSingularClaim()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 2, out long now);
            g.Deck.Table = Card.Queen;
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(4), now));
            Assert.AreEqual("P1 played 1 Queen. Allegedly.", g.Message);
        }

        [Test]
        public void Play_MustBeOneToThreeValidCards()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 3, out long now);
            Assert.AreEqual(Errors.PlayOneToThree, GameEngine.Act(g, 0, GameAction.Play(), now));
            Assert.AreEqual(Errors.PlayOneToThree, GameEngine.Act(g, 0, GameAction.Play(0, 1, 2, 3), now));
            Assert.AreEqual(Errors.PlayOneToThree, GameEngine.Act(g, 0, GameAction.Play(5), now), "index past the hand");
            Assert.AreEqual(Errors.PlayOneToThree, GameEngine.Act(g, 0, GameAction.Play(-1), now));
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, new GameAction { Type = ActionType.Play }, now), "missing indices");
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, GameAction.Call(), now), "poker actions don't exist in deck mode");
            Assert.AreEqual(5, g.Players[0].Hand.Count, "rejected plays change nothing");

            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(2, 2, 2, 9), now), "duplicates and bad indices are dropped");
            Assert.AreEqual(4, g.Players[0].Hand.Count);
            Assert.AreEqual(1, g.Deck.Last.Cards.Count);
        }

        [Test]
        public void Liar_NeedsAPreviousPlayBySomeoneElse()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 4, out long now);
            Assert.AreEqual(Errors.NothingToCall, GameEngine.Act(g, 0, GameAction.Liar(), now));
        }

        [Test]
        public void Reveal_Lie_TheLiarPullsAndStartsNextRound()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 5, out long now);
            g.Deck.Table = Card.King;
            g.Players[0].Hand = Hand(Card.Queen, Card.King, Card.Joker, Card.Ace, Card.Queen);
            g.Players[0].Gun.Bullet = 5; // survives this pull

            TestUtil.ActOk(g, ref now, 0, GameAction.Play(1, 3)); // King + Ace: one bad card makes the whole play a lie
            TestUtil.ActOk(g, ref now, 1, GameAction.Liar());
            Assert.AreEqual(SceneKind.DeckReveal, g.Scene.Kind);
            Assert.IsTrue(g.Scene.Lied);
            Assert.AreEqual(0, g.Scene.Accused);
            Assert.AreEqual(1, g.Scene.Caller);
            Assert.AreEqual(Card.King, g.Scene.Table);
            CollectionAssert.AreEqual(new[] { Card.Ace, Card.King }, g.Scene.Cards, "cards come out highest index first, as in engine.js");
            CollectionAssert.AreEqual(new[] { false, true }, g.Scene.Truth);
            Assert.AreEqual(FxKind.Lie, g.Fx.Kind);
            Assert.AreEqual(1, g.Pulls.Count);
            Assert.AreEqual(0, g.Pulls[0].Pid);
            Assert.AreEqual("got caught lying", g.Pulls[0].Why);

            // Spectators see the revealed cards too: that's the public moment.
            CollectionAssert.AreEqual(g.Scene.Cards, GameEngine.View(g, -1).Scene.Cards);

            TestUtil.TickUntil(g, ref now, x => x.Scene != null && x.Scene.Kind == SceneKind.Pull, "pull");
            Assert.AreEqual(0, g.Scene.Pid);
            Assert.AreEqual("1 in 6", g.Scene.Odds);
            TestUtil.TickUntil(g, ref now, x => x.Phase == Phase.Turn, "next round");
            Assert.IsTrue(g.Players[0].Alive);
            Assert.AreEqual(1, g.Players[0].Gun.Shots);
            Assert.AreEqual(0, g.Turn, "the loser starts the next round if they survived");
            Assert.IsNull(g.Deck.Last);
            foreach (var p in g.Players) Assert.AreEqual(5, p.Hand.Count, "fresh deal");
        }

        [Test]
        public void Reveal_Truth_WithJokerWild_TheCallerPulls()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 6, out long now);
            g.Deck.Table = Card.King;
            g.Players[0].Hand = Hand(Card.Queen, Card.King, Card.Joker, Card.Ace, Card.Queen);
            g.Players[1].Gun.Bullet = 0; // the caller dies on this pull

            TestUtil.ActOk(g, ref now, 0, GameAction.Play(1, 2)); // King + Joker: both truthful
            TestUtil.ActOk(g, ref now, 1, GameAction.Liar());
            Assert.IsFalse(g.Scene.Lied);
            CollectionAssert.AreEqual(new[] { true, true }, g.Scene.Truth);
            Assert.AreEqual(FxKind.Truth, g.Fx.Kind);
            Assert.AreEqual(1, g.Pulls[0].Pid);
            Assert.AreEqual("called it wrong", g.Pulls[0].Why);

            TestUtil.TickUntil(g, ref now, x => x.Scene != null && x.Scene.Kind == SceneKind.Pull && x.Scene.Stage == PullStage.Result, "pull result");
            Assert.IsTrue(g.Scene.Dead);
            Assert.IsFalse(g.Players[1].Alive);
            Assert.AreEqual(0, g.Players[1].Hand.Count);
            Assert.AreEqual(FxKind.Bang, g.Fx.Kind);
            CollectionAssert.Contains(Content.DeathLines, g.Scene.Line);

            TestUtil.TickUntil(g, ref now, x => x.Phase == Phase.Turn || x.Over, "next round");
            Assert.IsFalse(g.Over, "P1 is still a living human");
            Assert.AreEqual(2, g.Turn, "a dead loser's next living neighbour starts");
            Assert.AreEqual(0, g.Players[1].Hand.Count, "the dead get no cards");
        }

        [Test]
        public void ForcedCall_HumanOutOfCards_MustCallLiar()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 7, out long now);
            g.Players[1].Hand = new List<Card>();
            TestUtil.ActOk(g, ref now, 0, GameAction.Play(0));
            Assert.AreEqual(1, g.Turn);
            Assert.IsTrue(GameEngine.View(g, 1).MyTurn);
            Assert.AreEqual(Errors.OutOfCards, GameEngine.Act(g, 1, GameAction.Play(0), now));
            Assert.AreEqual(Errors.OutOfCards, GameEngine.Act(g, 1, GameAction.Play(), now));
            Assert.IsNull(GameEngine.Act(g, 1, GameAction.Liar(), now));
            Assert.AreEqual(1, g.Caller);
            Assert.AreEqual(WaitKind.DeckReveal, g.Wait.Kind);
        }

        [Test]
        public void ForcedCall_BotOutOfCards_AlwaysCalls()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var g = TestUtil.Start(GameMode.Deck, 1, 0, 100 + seed, out long now);
                g.Players[1].Hand = new List<Card>();
                Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(0), now));
                TestUtil.TickUntil(g, ref now, x => x.Wait != null && x.Wait.Kind == WaitKind.DeckReveal, "bot 1 calls");
                Assert.AreEqual(1, g.Caller);
                Assert.AreEqual(0, g.BotFallbacks);
            }
        }

        [Test]
        public void Bot_AlwaysCalls_AnImpossibleClaim()
        {
            // Bot 1 holds 3 Kings + 2 Jokers: only 3 truthful cards are left in the world, but 4 have been claimed.
            for (int seed = 0; seed < 50; seed++)
            {
                var g = TestUtil.Start(GameMode.Deck, 1, 0, 200 + seed, out long now);
                g.Deck.Table = Card.King;
                g.Players[1].Hand = Hand(Card.King, Card.King, Card.King, Card.Joker, Card.Joker);
                g.Deck.Claims[3] = 3;
                Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(0), now));
                TestUtil.TickUntil(g, ref now, x => x.Turn != 1 || x.Wait?.Kind == WaitKind.DeckReveal, "bot 1 acts");
                Assert.AreEqual(1, g.Caller, $"seed {seed}: bot should always call an impossible claim");
            }
        }

        [Test]
        public void Revolver_OddsShrink_AndTheSixthPullIsCertain()
        {
            for (int bullet = 0; bullet < 6; bullet++)
            {
                var g = GameEngine.Create(GameMode.Deck, TestUtil.Seats(2), 0, new Random(bullet));
                var p = g.Players[0];
                p.Gun.Bullet = bullet;
                int diedOn = -1;
                for (int pull = 1; pull <= 6 && diedOn < 0; pull++)
                {
                    g.Pulls = new List<Pull> { new Pull { Pid = 0, Why = "test" } };
                    g.After = new AfterPulls { Kind = GameMode.Deck, From = 0 };
                    GameEngine.NextPull(g);
                    Assert.AreEqual(SceneKind.Pull, g.Scene.Kind);
                    Assert.AreEqual($"1 in {7 - pull}", g.Scene.Odds);
                    Assert.AreEqual(PullStage.Spin, g.Scene.Stage);
                    Assert.IsFalse(GameEngine.View(g, 1).Scene.Dead, "the outcome isn't in the view during the spin");
                    GameEngine.PullResult(g);
                    Assert.AreEqual(PullStage.Result, g.Scene.Stage);
                    Assert.IsFalse(g.Scene.Jam, "deck revolvers never jam");
                    if (g.Scene.Dead) diedOn = pull;
                    else Assert.AreEqual(pull, p.Gun.Shots);
                }
                Assert.AreEqual(bullet + 1, diedOn, $"bullet in chamber {bullet}");
                Assert.IsFalse(p.Alive);
            }
        }

        [Test]
        public void Revolver_BulletChamberIsUniform()
        {
            var rng = new Random(99);
            var counts = new int[6];
            const int games = 6000;
            for (int i = 0; i < games; i++)
                foreach (var p in GameEngine.Create(GameMode.Deck, TestUtil.Seats(1), 0, rng).Players)
                    counts[p.Gun.Bullet]++;
            // 24000 samples, 4000 expected per chamber, sigma ~58.
            foreach (int c in counts) Assert.That(c, Is.InRange(3700, 4300), string.Join(",", counts));
        }
    }
}
