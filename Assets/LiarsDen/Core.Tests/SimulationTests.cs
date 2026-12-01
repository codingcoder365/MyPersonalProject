using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    /// <summary>
    /// Port of reference/web-prototype/tests/simulate.js: hundreds of full games per mode with a random-but-legal
    /// human seat plus 3 bots. Fails if any game stalls, any legal action errors, a bot needs the safety-net
    /// fallback, or a view leaks another player's hand. Every game is seeded, so failures are reproducible.
    /// </summary>
    public class SimulationTests
    {
        const int GamesPerMode = 300;   // same as simulate.js
        const int MaxSteps = 20000;     // 100 ms per step, same as simulate.js

        /// <summary>simulate.js legalHumanAction, for seat 0.</summary>
        static GameAction LegalHumanAction(Game g, GameMode mode, Random rng)
        {
            var p = g.Players[0];
            if (mode == GameMode.Deck)
            {
                bool canCall = g.Deck.Last != null && g.Deck.Last.Pid != 0;
                if (p.Hand.Count == 0) return GameAction.Liar();
                if (canCall && rng.NextDouble() < 0.4) return GameAction.Liar();
                return GameAction.Play(0);
            }
            if (g.Poker.AllIn >= 0) return rng.NextDouble() < 0.5 ? GameAction.Match() : GameAction.Fold();
            var opts = new List<ActionType> { ActionType.Call, ActionType.Call, ActionType.Fold, ActionType.AllIn };
            if (!p.CowardUsed) opts.Add(ActionType.Coward);
            return new GameAction { Type = opts[rng.Next(opts.Count)] };
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void FullGames_OneHumanThreeBots_AlwaysFinish_WithoutErrorsOrLeaks(GameMode mode)
        {
            int finished = 0, houseWins = 0, humanWins = 0, botFallbacks = 0;
            long totalSteps = 0;
            for (int gi = 0; gi < GamesPerMode; gi++)
            {
                int seed = (mode == GameMode.Deck ? 10000 : 20000) + gi;
                var humanRng = new Random(seed * 31 + 7);
                var g = GameEngine.Create(mode, new[] { new HumanSeat("Human", "🦝", "h") }, 0, new Random(seed));
                long now = 0;
                int steps = 0;
                while (!g.Over && steps < MaxSteps)
                {
                    now += 100;
                    steps++;
                    if (g.Phase == Phase.Turn && g.Turn == 0 && g.Players[0].Alive)
                    {
                        var a = LegalHumanAction(g, mode, humanRng);
                        var err = GameEngine.Act(g, 0, a, now);
                        if (err != null) Assert.Fail($"[{mode}] game {gi} (seed {seed}): unexpected error for {a}: {err}");
                    }
                    GameEngine.Tick(g, now);
                    ViewChecks.AssertNoLeak(g, GameEngine.View(g, 0), 0);
                    ViewChecks.AssertNoLeak(g, GameEngine.View(g, -1), -1);
                }
                if (!g.Over) Assert.Fail($"[{mode}] game {gi} (seed {seed}) stalled in phase {g.Phase}, msg '{g.Message}'");
                finished++;
                totalSteps += steps;
                botFallbacks += g.BotFallbacks;
                if (g.Result.Winner < 0) houseWins++;
                else if (g.Result.Winner == 0) humanWins++;
            }
            TestContext.WriteLine($"{mode}: {finished} games finished, avg {totalSteps / (double)finished * 0.1:F0} s of game time, " +
                                  $"human won {humanWins}, house won {houseWins}, bot fallbacks {botFallbacks}");
            Assert.AreEqual(GamesPerMode, finished);
            Assert.AreEqual(0, botFallbacks, "bots chose an illegal action and needed the safety net");
        }

        /// <summary>
        /// Not in simulate.js: 1–4 humans playing legal moves (including switches and multi-card plays) while
        /// random seats spam random, often invalid actions every tick, like a buggy or hostile phone would.
        /// Act must never throw, garbage must never break the game, and all seats' views must stay private.
        /// </summary>
        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void FullGames_ManyHumans_WithGarbageActions_NeverThrow_AndFinish(GameMode mode)
        {
            const int games = 100;
            for (int gi = 0; gi < games; gi++)
            {
                int seed = (mode == GameMode.Deck ? 30000 : 40000) + gi;
                var rng = new Random(seed * 17 + 3);
                int humans = 1 + gi % 4;
                var g = GameEngine.Create(mode, TestUtil.Seats(humans), 0, new Random(seed));
                long now = 0;
                int steps = 0;
                while (!g.Over && steps < MaxSteps)
                {
                    now += 100;
                    steps++;
                    GameEngine.Act(g, rng.Next(-1, 5), RandomAction(rng), now); // result ignored: errors are expected
                    if (g.Phase == Phase.Turn && g.Players[g.Turn].Human && g.Players[g.Turn].Alive)
                    {
                        int seat = g.Turn;
                        var a = LegalAction(g, seat, rng, now);
                        var err = GameEngine.Act(g, seat, a, now);
                        if (err != null) Assert.Fail($"[{mode}] game {gi} (seed {seed}): legal {a} by seat {seat} failed: {err}");
                    }
                    GameEngine.Tick(g, now);
                    for (int s = -1; s < 4; s++) ViewChecks.AssertNoLeak(g, GameEngine.View(g, s), s);
                }
                if (!g.Over) Assert.Fail($"[{mode}] game {gi} (seed {seed}) stalled in phase {g.Phase}, msg '{g.Message}'");
                Assert.AreEqual(0, g.BotFallbacks);
            }
        }

        static GameAction RandomAction(Random rng)
        {
            if (rng.Next(10) == 0) return null;
            var a = new GameAction { Type = (ActionType)rng.Next(-1, 9), Index = rng.Next(-2, 4) };
            if (rng.Next(5) > 0)
            {
                a.Indices = new int[rng.Next(0, 5)];
                for (int i = 0; i < a.Indices.Length; i++) a.Indices[i] = rng.Next(-2, 8);
            }
            return a;
        }

        /// <summary>A legal move for any human seat. In poker it may switch a card first (which keeps the turn).</summary>
        static GameAction LegalAction(Game g, int seat, Random rng, long now)
        {
            var p = g.Players[seat];
            if (g.Mode == GameMode.Deck)
            {
                bool canCall = g.Deck.Last != null && g.Deck.Last.Pid != seat;
                if (p.Hand.Count == 0 || (canCall && rng.NextDouble() < 0.35)) return GameAction.Liar();
                var idx = new List<int>();
                for (int i = 0; i < p.Hand.Count; i++) idx.Add(i);
                int n = 1 + rng.Next(Math.Min(3, p.Hand.Count));
                var pick = new int[n];
                for (int k = 0; k < n; k++)
                {
                    int j = rng.Next(idx.Count);
                    pick[k] = idx[j];
                    idx.RemoveAt(j);
                }
                return GameAction.Play(pick);
            }
            var ph = g.Poker;
            if (ph.AllIn < 0 && ph.Stage <= 1 && !ph.Switched[seat] && rng.NextDouble() < 0.3)
            {
                var err = GameEngine.Act(g, seat, GameAction.Switch(rng.Next(2)), now);
                if (err != null) Assert.Fail($"legal switch failed: {err}");
                Assert.AreEqual(Phase.Turn, g.Phase, "switching must not end the turn");
                Assert.AreEqual(seat, g.Turn, "switching must not end the turn");
            }
            if (ph.AllIn >= 0)
            {
                double r = rng.NextDouble();
                if (r < 0.1 && !p.CowardUsed) return GameAction.Coward();
                return r < 0.55 ? GameAction.Match() : GameAction.Fold();
            }
            var opts = new List<ActionType> { ActionType.Call, ActionType.Call, ActionType.Call, ActionType.Fold, ActionType.AllIn };
            if (!p.CowardUsed) opts.Add(ActionType.Coward);
            return new GameAction { Type = opts[rng.Next(opts.Count)] };
        }

        /// <summary>simulate.js disconnect test: 3 humans, two leave mid-game, the game must still finish.</summary>
        [TestCase(GameMode.Poker)]
        [TestCase(GameMode.Deck)]
        public void Disconnect_TwoHumansBotified_GameStillFinishes(GameMode mode)
        {
            var g = GameEngine.Create(mode, new[]
            {
                new HumanSeat("A", "🦝", "a"), new HumanSeat("B", "🦊", "b"), new HumanSeat("C", "🐸", "c"),
            }, 0, new Random(mode == GameMode.Poker ? 777 : 778));
            long now = 0;
            for (int i = 0; i < 30; i++)
            {
                now += 100;
                GameEngine.Tick(g, now);
            }
            GameEngine.Botify(g, 1, now);
            GameEngine.Botify(g, 2, now);
            Assert.IsFalse(g.Players[1].Human);
            Assert.IsFalse(g.Players[2].Human);
            StringAssert.EndsWith("🤖", g.Players[1].Name);

            int s = 0;
            while (!g.Over && s < 50000)
            {
                now += 100;
                s++;
                if (g.Phase == Phase.Turn && g.Turn == 0)
                {
                    GameAction a;
                    if (mode == GameMode.Poker) a = g.Poker.AllIn >= 0 ? GameAction.Match() : GameAction.Call();
                    else a = g.Players[0].Hand.Count == 0 ? GameAction.Liar() : GameAction.Play(0);
                    GameEngine.Act(g, 0, a, now);
                }
                GameEngine.Tick(g, now);
            }
            Assert.IsTrue(g.Over, "disconnect test stalled");
            Assert.AreEqual(0, g.BotFallbacks);
        }
    }
}
