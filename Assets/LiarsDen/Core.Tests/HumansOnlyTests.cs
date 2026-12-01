using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    public sealed class HumansOnlyTests
    {
        static HumanSeat[] Humans(int count)
        { var seats = new HumanSeat[count]; for (int i = 0; i < count; i++) seats[i] = new HumanSeat("Player" + i, "🦝", "p" + i); return seats; }

        [TestCase(GameMode.Deck, 2)] [TestCase(GameMode.Deck, 3)]
        [TestCase(GameMode.Poker, 2)] [TestCase(GameMode.Poker, 3)]
        public void ActualHumansOnlyGamesFinishWithoutInactiveTurnsOrHands(GameMode mode, int count)
        {
            for (int seed = 0; seed < 80; seed++)
            {
                var rng = new Random(seed * 41 + 3);
                var g = GameEngine.Create(mode, Humans(count), 0, new Random(seed), false);
                for (int step = 0; step < 10000 && !g.Over; step++)
                {
                    long now = step * 100L;
                    if (g.Phase == Phase.Turn)
                    {
                        Assert.That(g.Turn, Is.LessThan(count));
                        var p = g.Players[g.Turn];
                        GameAction action;
                        if (mode == GameMode.Deck)
                            action = p.Hand.Count == 0 || g.Deck.Last != null && g.Deck.Last.Pid != p.Pid && rng.NextDouble() < .45
                                ? GameAction.Liar() : GameAction.Play(0);
                        else action = g.Poker.AllIn >= 0 ? (rng.NextDouble() < .5 ? GameAction.Match() : GameAction.Fold())
                            : rng.NextDouble() < .35 ? GameAction.AllIn() : rng.NextDouble() < .35 ? GameAction.Fold() : GameAction.Call();
                        Assert.That(GameEngine.Act(g, p.Pid, action, now), Is.Null);
                    }
                    GameEngine.Tick(g, now);
                    var view = GameEngine.View(g, -1);
                    Assert.That(view.Players.Length, Is.EqualTo(4));
                    for (int i = count; i < 4; i++)
                    {
                        Assert.That(view.Players[i].Participating, Is.False);
                        Assert.That(view.Players[i].Alive || view.Players[i].Human, Is.False);
                        Assert.That(view.Players[i].Cards, Is.Zero);
                        Assert.That(GameEngine.View(g, i).Hand, Is.Null);
                    }
                }
                Assert.That(g.Over, Is.True, mode + " seed " + seed);
                Assert.That(g.Result.Winner, Is.InRange(0, count - 1));
                Assert.That(g.BotFallbacks, Is.Zero);
            }
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void DefaultAndExplicitBotFillHaveIdenticalSeededCreation(GameMode mode)
        {
            for (int seed = 0; seed < 30; seed++)
            {
                var a = GameEngine.Create(mode, Humans(1), 0, new Random(seed));
                var b = GameEngine.Create(mode, Humans(1), 0, new Random(seed), true);
                Assert.That(a.Wait.Starter, Is.EqualTo(b.Wait.Starter));
                Assert.That(a.House, Is.EqualTo(b.House));
                for (int i = 0; i < 4; i++) Assert.That(a.Players[i].Gun.Bullet, Is.EqualTo(b.Players[i].Gun.Bullet));
                GameEngine.Tick(a, 1000); GameEngine.Tick(b, 1000);
                Assert.That(a.Turn, Is.EqualTo(b.Turn));
                for (int i = 0; i < 4; i++) Assert.That(a.Players[i].Hand, Is.EqualTo(b.Players[i].Hand));
            }
        }

        [Test]
        public void HumansOnlyRejectsFewerThanTwoAndForfeitsAtomically()
        {
            Assert.Throws<ArgumentException>(() => GameEngine.Create(GameMode.Deck, Humans(1), 0, null, false));
            var g = GameEngine.Create(GameMode.Deck, Humans(2), 0, new Random(1), false);
            Assert.That(GameEngine.Forfeit(g, new[] { 0, 1 }, 1), Is.True);
            Assert.That(g.Result.Winner, Is.EqualTo(-1));
            int version = g.Version;
            Assert.That(GameEngine.Forfeit(g, 1, 2), Is.False);
            Assert.That(g.Version, Is.EqualTo(version));
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void DepartureRepairsRoundStarterAndCurrentTurnWithoutBotifying(GameMode mode)
        {
            var g = GameEngine.Create(mode, Humans(4), 0, new Random(4), false);
            int first = g.Wait.Starter;
            GameEngine.Forfeit(g, first, 10);
            Assert.That(g.Wait.Starter, Is.Not.EqualTo(first));
            GameEngine.Tick(g, 1000);
            int current = g.Turn;
            Assert.That(GameEngine.Forfeit(g, current, 1001), Is.True);
            Assert.That(g.Players[current].Participating && g.Players[current].Human, Is.True);
            Assert.That(g.Players[current].Alive, Is.False);
            Assert.That(g.Phase, Is.EqualTo(Phase.Turn));
            Assert.That(g.Players[g.Turn].Alive, Is.True);
        }

        [TestCase(GameMode.Deck)] [TestCase(GameMode.Poker)]
        public void DepartingPublicPullVictimCannotReceiveStaleScheduledOutcome(GameMode mode)
        {
            var g = GameEngine.Create(mode, Humans(3), 0, new Random(5), false);
            GameEngine.Tick(g, 1000);
            g.After = new AfterPulls { Kind = mode, From = 0 };
            g.Pulls = new List<Pull> { new Pull { Pid = 0, Bullets = 1, Why = "public test" } };
            GameEngine.NextPull(g);
            Assert.That(g.Scene.Pid, Is.Zero);
            GameEngine.Forfeit(g, 0, 1100);
            Assert.That(g.Scene == null || g.Scene.Kind != SceneKind.Pull || g.Scene.Pid != 0, Is.True);
            Assert.That(g.Wait == null || g.Wait.Kind != WaitKind.PullResult, Is.True);
            Assert.That(g.Players[g.Turn].Alive, Is.True);
        }
    }
}
