using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    /// <summary>Liar's Poker rules (docs/GAME_DESIGN.md "Mode 2") and the 8-chamber revolver. Four humans so every move is scripted.</summary>
    public class PokerRuleTests
    {
        static Game StartFourHumans(int seed, out long now)
        {
            var g = TestUtil.Start(GameMode.Poker, 4, 0, seed, out now);
            Assert.AreEqual(Phase.Turn, g.Phase);
            Assert.AreEqual(0, g.Turn);
            return g;
        }

        static void SetCards(Game g, string board, params string[] hands)
        {
            g.Poker.Board = TestUtil.Cards(board);
            for (int i = 0; i < hands.Length; i++) g.Players[i].Hand = TestUtil.Cards(hands[i]);
        }

        static void AssertPulls(Game g, params (int pid, int bullets, string why)[] expected)
        {
            Assert.AreEqual(expected.Length, g.Pulls.Count, "pull count");
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i].pid, g.Pulls[i].Pid, $"pull {i} seat");
                Assert.AreEqual(expected[i].bullets, g.Pulls[i].Bullets, $"pull {i} bullets");
                Assert.AreEqual(expected[i].why, g.Pulls[i].Why, $"pull {i} reason");
            }
        }

        [Test]
        public void Deal_EveryoneAntesOneBullet_BoardFaceDown()
        {
            var g = StartFourHumans(1, out _);
            var ph = g.Poker;
            foreach (var p in g.Players) Assert.AreEqual(2, p.Hand.Count);
            Assert.AreEqual(5, ph.Board.Count);
            Assert.AreEqual(52 - 8 - 5, ph.Deck.Count);
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1 }, ph.Bets);
            Assert.AreEqual(0, ph.Stage);
            Assert.AreEqual(0, ph.Shown);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, ph.Queue);
            var v = GameEngine.View(g, 0);
            Assert.AreEqual(0, v.Poker.Board.Count);
            Assert.AreEqual(4, v.Poker.Pot);
            Assert.AreEqual(-1, v.Poker.AllIn);

            var all = new HashSet<Card>(ph.Deck);
            all.UnionWith(ph.Board);
            foreach (var p in g.Players) all.UnionWith(p.Hand);
            Assert.AreEqual(52, all.Count, "every card dealt exactly once");
        }

        [Test]
        public void FourBettingRounds_FoldersPullAtEndOfHand_WithTheirBet()
        {
            var g = StartFourHumans(2, out long now);
            SetCards(g, "2c 7d 9h Js Kc", "Qd 3c", "As Ah", "3d 4h", "5s 6d");

            for (int s = 0; s < 4; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());
            Assert.AreEqual(1, g.Poker.Stage, "the flop");
            Assert.AreEqual(3, g.Poker.Shown);
            Assert.AreEqual(3, GameEngine.View(g, -1).Poker.Board.Count);
            CollectionAssert.AreEqual(new[] { 2, 2, 2, 2 }, g.Poker.Bets);

            TestUtil.ActOk(g, ref now, 0, GameAction.Fold());
            Assert.IsTrue(g.Poker.Folded[0]);
            Assert.IsNull(g.Scene, "folders don't pull right away");
            Assert.AreEqual(0, g.Pulls.Count);
            for (int s = 1; s < 4; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());
            Assert.AreEqual(2, g.Poker.Stage, "the turn");
            Assert.AreEqual(4, g.Poker.Shown);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, g.Poker.Queue, "the folder is skipped");

            for (int s = 1; s < 4; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());
            Assert.AreEqual(3, g.Poker.Stage, "the river");
            Assert.AreEqual(5, g.Poker.Shown);
            Assert.AreEqual(Errors.CantSwitch, GameEngine.Act(g, 1, GameAction.Switch(0), now), "no switching after the flop");

            for (int s = 1; s < 4; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());
            Assert.AreEqual(SceneKind.Showdown, g.Scene.Kind);
            CollectionAssert.AreEqual(new[] { 1 }, g.Scene.Winners);
            Assert.AreEqual(3, g.Scene.Rows.Count, "the folder's hand stays hidden");
            Assert.AreEqual("a pair of Aces", g.Scene.Rows[0].Name);
            Assert.AreEqual("King high", g.Scene.Rows[1].Name);
            Assert.IsTrue(g.Scene.Rows[0].Win);
            Assert.AreEqual("Showdown!", g.Message);
            AssertPulls(g, (0, 2, "folded"), (2, 5, "lost the showdown"), (3, 5, "lost the showdown"));
        }

        [Test]
        public void AllIn_OthersMustMatchOrFold_ThenStraightToShowdown()
        {
            var g = StartFourHumans(3, out long now);
            SetCards(g, "Kc 9d 5h 3s Jc", "As Ah", "2d 8h", "4c 4d", "6s 7s");

            TestUtil.ActOk(g, ref now, 0, GameAction.AllIn());
            Assert.AreEqual(8, g.Poker.Bets[0]);
            Assert.AreEqual(0, g.Poker.AllIn);
            Assert.IsTrue(GameEngine.View(g, 2).Players[0].AllIn);
            Assert.AreEqual(1, g.Turn);

            Assert.AreEqual(Errors.AllInMatchOrFold, GameEngine.Act(g, 1, GameAction.Call(), now));
            Assert.AreEqual(Errors.AllInMatchOrFold, GameEngine.Act(g, 1, GameAction.AllIn(), now));
            Assert.AreEqual(Errors.CantSwitch, GameEngine.Act(g, 1, GameAction.Switch(0), now));
            TestUtil.ActOk(g, ref now, 1, GameAction.Match());
            Assert.AreEqual(8, g.Poker.Bets[1]);
            TestUtil.ActOk(g, ref now, 2, GameAction.Fold());
            Assert.AreEqual(1, g.Poker.Bets[2]);

            Assert.IsNull(GameEngine.Act(g, 3, GameAction.Coward(), now));
            bool sawAnotherTurn = false;
            TestUtil.TickUntil(g, ref now, x =>
            {
                if (x.Phase == Phase.Turn) sawAnotherTurn = true;
                return x.Scene != null;
            }, "showdown");
            Assert.IsFalse(sawAnotherTurn, "no more betting after everyone answers an all-in");
            Assert.AreEqual(SceneKind.Showdown, g.Scene.Kind);
            Assert.AreEqual(5, g.Poker.Shown, "the rest of the board is revealed");
            Assert.AreEqual(5, GameEngine.View(g, 2).Poker.Board.Count);
            CollectionAssert.AreEqual(new[] { 0 }, g.Scene.Winners);
            AssertPulls(g, (2, 1, "folded"), (1, 8, "lost the showdown"));

            TestUtil.TickUntil(g, ref now, x => x.Scene != null && x.Scene.Kind == SceneKind.Pull, "pull");
            Assert.AreEqual("1 of 8 loaded", g.Scene.Odds);
        }

        [Test]
        public void AllIn_Tie_SplitsTheHand_NobodyLosesTheShowdown()
        {
            var g = StartFourHumans(4, out long now);
            SetCards(g, "As Ks Qs Js Ts", "2c 3d", "4c 5d", "6c 7d", "8c 9d"); // everyone plays the royal flush on the board
            TestUtil.ActOk(g, ref now, 0, GameAction.AllIn());
            TestUtil.ActOk(g, ref now, 1, GameAction.Match());
            TestUtil.ActOk(g, ref now, 2, GameAction.Fold());
            TestUtil.ActOk(g, ref now, 3, GameAction.Fold());
            Assert.AreEqual(SceneKind.Showdown, g.Scene.Kind);
            CollectionAssert.AreEqual(new[] { 0, 1 }, g.Scene.Winners);
            Assert.AreEqual("a straight flush", g.Scene.Rows[0].Name);
            AssertPulls(g, (2, 1, "folded"), (3, 1, "folded"));
        }

        [Test]
        public void EveryoneElseFolds_LastPlayerTakesTheHand_NoShowdown()
        {
            var g = StartFourHumans(5, out long now);
            TestUtil.ActOk(g, ref now, 0, GameAction.Call());
            TestUtil.ActOk(g, ref now, 1, GameAction.Fold());
            TestUtil.ActOk(g, ref now, 2, GameAction.Fold());
            Assert.IsNull(GameEngine.Act(g, 3, GameAction.Fold(), now));
            TestUtil.TickUntil(g, ref now, x => x.Wait?.Kind == WaitKind.Pulls, "hand over");
            Assert.IsNull(g.Scene, "no showdown scene");
            Assert.AreEqual("Everyone else folded. P1 takes the hand.", g.Message);
            Assert.AreEqual(0, g.Poker.Shown, "the board stays hidden");
            AssertPulls(g, (1, 1, "folded"), (2, 1, "folded"), (3, 1, "folded"));
        }

        [Test]
        public void CowardsFold_NoPull_AndOnlyOncePerGame()
        {
            var g = StartFourHumans(6, out long now);
            var firstHand = g.Poker;
            TestUtil.ActOk(g, ref now, 0, GameAction.Coward());
            Assert.IsTrue(g.Players[0].CowardUsed);
            Assert.IsTrue(g.Poker.Coward[0]);
            Assert.IsTrue(GameEngine.View(g, 0).CowardUsed);
            Assert.IsTrue(GameEngine.View(g, 1).Players[0].Coward);
            Assert.AreEqual("P1 burned the one coward’s fold. No trigger this hand.", g.Message);
            TestUtil.ActOk(g, ref now, 1, GameAction.Fold());
            Assert.IsNull(GameEngine.Act(g, 2, GameAction.Fold(), now));
            TestUtil.TickUntil(g, ref now, x => x.Wait?.Kind == WaitKind.Pulls, "hand over");
            AssertPulls(g, (1, 1, "folded"), (2, 1, "folded"));

            // Play into the next hand until it's seat 0's turn again.
            TestUtil.TickUntil(g, ref now, x =>
            {
                if (x.Over) Assert.Fail("game ended unexpectedly");
                if (x.Phase != Phase.Turn) return false;
                if (x.Poker != firstHand && x.Turn == 0) return true;
                Assert.IsNull(GameEngine.Act(x, x.Turn, GameAction.Call(), now));
                return false;
            }, "seat 0's turn in the next hand");
            Assert.AreEqual(GameEngine.NextAlive(g, 0), g.Poker.Starter, "the starter moves to the next living player");
            Assert.AreEqual(Errors.CowardUsed, GameEngine.Act(g, 0, GameAction.Coward(), now));
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Fold(), now));
        }

        [Test]
        public void Switch_OncePerHand_KeepsTheTurn_OnlyPreflopOrFlop()
        {
            var g = StartFourHumans(7, out long now);
            var ph = g.Poker;
            int deckBefore = ph.Deck.Count;
            var top = ph.Deck[ph.Deck.Count - 1];
            var kept = g.Players[0].Hand[0];
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Switch(1), now));
            Assert.AreEqual(kept, g.Players[0].Hand[0]);
            Assert.AreEqual(top, g.Players[0].Hand[1], "the new card comes off the deck");
            Assert.AreEqual(deckBefore - 1, ph.Deck.Count);
            Assert.AreEqual(Phase.Turn, g.Phase, "switching doesn't end your turn");
            Assert.AreEqual(0, g.Turn);
            Assert.IsTrue(GameEngine.View(g, 0).Switched);
            Assert.AreEqual("Switch!", g.Bubbles[0].Text);
            Assert.AreEqual(Errors.CantSwitch, GameEngine.Act(g, 0, GameAction.Switch(0), now), "once per hand");
            TestUtil.ActOk(g, ref now, 0, GameAction.Call());

            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 1, GameAction.Switch(2), now));
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 1, GameAction.Switch(-1), now));
            for (int s = 1; s < 4; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());

            Assert.AreEqual(1, ph.Stage, "the flop");
            Assert.AreEqual(Errors.CantSwitch, GameEngine.Act(g, 0, GameAction.Switch(0), now), "seat 0 already switched this hand");
            for (int s = 0; s < 2; s++) TestUtil.ActOk(g, ref now, s, GameAction.Call());
            Assert.IsNull(GameEngine.Act(g, 2, GameAction.Switch(0), now), "switching on the flop is allowed");
            TestUtil.ActOk(g, ref now, 2, GameAction.Call());
            TestUtil.ActOk(g, ref now, 3, GameAction.Call());

            Assert.AreEqual(2, ph.Stage, "the turn");
            TestUtil.ActOk(g, ref now, 0, GameAction.Call());
            Assert.AreEqual(Errors.CantSwitch, GameEngine.Act(g, 1, GameAction.Switch(0), now), "no switching after the flop");
        }

        [Test]
        public void Call_IsCappedAtEightBullets_AndMatchNeedsAnAllIn()
        {
            var g = StartFourHumans(8, out long now);
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, GameAction.Match(), now), "nothing to match");
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, GameAction.Play(0), now), "deck actions don't exist in poker");
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, GameAction.Liar(), now));
            g.Poker.Bets[0] = 8;
            TestUtil.ActOk(g, ref now, 0, GameAction.Call());
            Assert.AreEqual(8, g.Poker.Bets[0]);
        }

        [Test]
        public void Revolver_DeathChanceIsBulletsOverEight_FullyLoadedJams5Percent()
        {
            const int n = 4000;
            var g = GameEngine.Create(GameMode.Poker, TestUtil.Seats(2), 0, new Random(12345));
            for (int b = 1; b <= 8; b++)
            {
                int deaths = 0;
                for (int i = 0; i < n; i++)
                {
                    g.Pulls = new List<Pull> { new Pull { Pid = 0, Bullets = b, Why = "test" } };
                    GameEngine.NextPull(g);
                    if (g.PullDead) deaths++;
                }
                Assert.AreEqual(b >= 8 ? "8 of 8 loaded, jams 5% of the time" : $"{b} of 8 loaded", g.Scene.Odds);
                double expected = b >= 8 ? 0.95 : b / 8.0;
                double sigma = Math.Sqrt(expected * (1 - expected) / n);
                Assert.That(deaths / (double)n, Is.InRange(expected - 4 * sigma - 0.002, expected + 4 * sigma + 0.002), $"{b} bullets");
            }

            // A survived pull at 8 bullets is a jam; at fewer bullets it's a plain click. Poker never advances Shots.
            foreach (int b in new[] { 8, 3 })
            {
                do
                {
                    g.Pulls = new List<Pull> { new Pull { Pid = 0, Bullets = b, Why = "test" } };
                    GameEngine.NextPull(g);
                } while (g.PullDead);
                GameEngine.PullResult(g);
                Assert.IsFalse(g.Scene.Dead);
                Assert.AreEqual(b == 8, g.Scene.Jam, $"{b} bullets");
                Assert.AreEqual(FxKind.Click, g.Fx.Kind);
                Assert.IsTrue(g.Players[0].Alive);
                Assert.AreEqual(0, g.Players[0].Gun.Shots);
            }
        }
    }
}
