using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    /// <summary>Host-only match statistics behind the room's placement points and awards. Rules and RNG are unchanged.</summary>
    public sealed class MatchStatsTests
    {
        [Test]
        public void DeckCountsLiesCaughtLiesGoodAndBadCallsAndSurvivedShots()
        {
            var g = TestUtil.Start(GameMode.Deck, 4, 0, 11, out long now);
            Assert.That(g.RoundNumber, Is.EqualTo(1));
            g.Deck.Table = Card.King;
            g.Players[0].Hand = new List<Card> { Card.Queen, Card.King, Card.Ace, Card.King, Card.Queen };
            g.Players[1].Hand = new List<Card> { Card.King, Card.King, Card.Queen, Card.Ace, Card.Ace };

            TestUtil.ActOk(g, ref now, 0, GameAction.Play(0));          // a Queen claimed as a King: a lie
            Assert.That(g.Players[0].LiesTold, Is.EqualTo(1));
            g.Players[0].Gun.Bullet = 5;                                // survive the coming pull
            TestUtil.ActOk(g, ref now, 1, GameAction.Liar());
            TestUtil.TickUntil(g, ref now, x => x.Scene != null && x.Scene.Kind == SceneKind.DeckReveal, "reveal");
            Assert.That(g.Players[0].LiesCaught, Is.EqualTo(1));
            Assert.That(g.Players[1].GoodCalls, Is.EqualTo(1));
            Assert.That(g.Players[1].BadCalls, Is.Zero);
            TestUtil.TickUntil(g, ref now, x => x.Scene != null && x.Scene.Kind == SceneKind.Pull && x.Scene.Stage == PullStage.Result, "pull result");
            Assert.That(g.Players[0].ShotsSurvived, Is.EqualTo(1));
            Assert.That(g.Players[0].OutRound, Is.Zero, "a survivor is still in");

            // Next round: the loser (seat 0) starts. An honest King gets wrongly called.
            TestUtil.TickUntil(g, ref now, x => x.Phase == Phase.Turn && x.RoundNumber == 2, "round two");
            g.Deck.Table = Card.King;
            g.Players[g.Turn].Hand = new List<Card> { Card.King, Card.Queen, Card.Queen, Card.Ace, Card.Ace };
            int honest = g.Turn, caller = (g.Turn + 1) % 4;
            TestUtil.ActOk(g, ref now, honest, GameAction.Play(0));
            Assert.That(g.Players[honest].LiesTold, Is.EqualTo(honest == 0 ? 1 : 0), "telling the truth adds no lie");
            g.Players[caller].Gun.Bullet = g.Players[caller].Gun.Shots;  // the wrong caller drinks the spiked shot
            TestUtil.ActOk(g, ref now, caller, GameAction.Liar());
            TestUtil.TickUntil(g, ref now, x => !x.Players[caller].Alive, "wrong caller out");
            Assert.That(g.Players[caller].BadCalls, Is.EqualTo(1));
            Assert.That(g.Players[caller].OutRound, Is.EqualTo(2), "eliminations record their round for placement ties");
        }

        [Test]
        public void PokerCountsAllInsAndHandsAndForfeitRecordsTheRound()
        {
            var g = TestUtil.Start(GameMode.Poker, 4, 0, 3, out long now);
            Assert.That(g.RoundNumber, Is.EqualTo(1));
            Assert.That(GameEngine.Act(g, 0, GameAction.AllIn(), now), Is.Null);
            Assert.That(g.Players[0].AllIns, Is.EqualTo(1));
            Assert.That(GameEngine.Forfeit(g, 3, now), Is.True);
            Assert.That(g.Players[3].OutRound, Is.EqualTo(1));
        }

        [Test]
        public void StatsNeverReachAView()
        {
            foreach (var type in new[] { typeof(GameView), typeof(PlayerView) })
                foreach (var name in new[] { "LiesTold", "LiesCaught", "GoodCalls", "BadCalls", "ShotsSurvived", "AllIns", "OutRound" })
                {
                    Assert.That(type.GetField(name), Is.Null, type.Name + "." + name);
                    Assert.That(type.GetProperty(name), Is.Null, type.Name + "." + name);
                }
        }

        [Test]
        public void CountingStatsDoesNotChangeASeededGame()
        {
            // Same seed, same random legal play: the outcome is identical whether or not anyone reads the stats.
            string Play(bool readStats)
            {
                var rng = new System.Random(5);
                var g = GameEngine.Create(GameMode.Deck, TestUtil.Seats(2), 0, new System.Random(77));
                long now = 0; int guard = 0;
                while (!g.Over && guard++ < 20000)
                {
                    now += 100;
                    if (g.Phase == Phase.Turn && g.Players[g.Turn].Human)
                    {
                        var p = g.Players[g.Turn];
                        var a = p.Hand.Count == 0 || (g.Deck.Last != null && g.Deck.Last.Pid != g.Turn && rng.NextDouble() < .4)
                            ? GameAction.Liar() : GameAction.Play(0);
                        GameEngine.Act(g, g.Turn, a, now);
                    }
                    else GameEngine.Tick(g, now);
                    if (readStats) foreach (var p in g.Players) { var _ = p.LiesTold + p.GoodCalls + p.ShotsSurvived + p.OutRound; }
                }
                return g.Result.Winner + ":" + g.Version + ":" + g.SceneId;
            }
            Assert.That(Play(true), Is.EqualTo(Play(false)));
        }
    }
}
