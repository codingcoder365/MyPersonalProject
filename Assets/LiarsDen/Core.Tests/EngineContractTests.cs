using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    /// <summary>The Create / Act / Tick / View / Botify contract from CLAUDE.md.</summary>
    public class EngineContractTests
    {
        [Test]
        public void Create_SeatsHumansFirst_BotsFillToFour()
        {
            var g = GameEngine.Create(GameMode.Deck, TestUtil.Seats(2), 0, new Random(1));
            Assert.AreEqual(4, g.Players.Length);
            Assert.IsTrue(g.Players[0].Human && g.Players[1].Human);
            Assert.AreEqual("P1", g.Players[0].Name);
            Assert.AreEqual("key1", g.Players[1].Key);
            Assert.IsFalse(g.Players[2].Human || g.Players[3].Human);
            Assert.AreEqual("Lucky Lou", g.Players[2].Name);
            Assert.AreEqual("Madame Vex", g.Players[3].Name);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(i, g.Players[i].Pid);
                Assert.IsTrue(g.Players[i].Alive);
                Assert.That(g.Players[i].Gun.Bullet, Is.InRange(0, 5));
                Assert.AreEqual(0, g.Players[i].Gun.Shots);
            }
            Assert.AreEqual(Phase.Busy, g.Phase);
            Assert.AreEqual(WaitKind.Round, g.Wait.Kind);
            Assert.AreEqual(Timing.Round, g.Wait.At);
            Assert.IsFalse(GameEngine.Tick(g, Timing.Round - 1), "nothing happens before the first deal");
            Assert.IsTrue(GameEngine.Tick(g, Timing.Round));
        }

        [Test]
        public void Create_MoreThanFourHumans_OnlyFourSeated()
        {
            var g = GameEngine.Create(GameMode.Poker, TestUtil.Seats(6), 0, new Random(1));
            Assert.AreEqual(4, g.Players.Length);
            foreach (var p in g.Players) Assert.IsTrue(p.Human);
        }

        [Test]
        public void Act_RejectsWrongSeatsAndStates()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 5, out long now);
            Assert.AreEqual(Errors.NotYourTurn, GameEngine.Act(g, 1, GameAction.Play(0), now));
            Assert.AreEqual(Errors.NotInHand, GameEngine.Act(g, 2, GameAction.Play(0), now), "bots can't be driven by Act");
            Assert.AreEqual(Errors.NotInHand, GameEngine.Act(g, -1, GameAction.Play(0), now));
            Assert.AreEqual(Errors.NotInHand, GameEngine.Act(g, 4, GameAction.Play(0), now));
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, null, now));
            Assert.AreEqual(Errors.BadAction, GameEngine.Act(g, 0, new GameAction { Type = (ActionType)99 }, now));

            g.Players[1].Alive = false;
            Assert.AreEqual(Errors.NotInHand, GameEngine.Act(g, 1, GameAction.Liar(), now), "the dead don't play");

            int v = g.Version;
            Assert.IsNotNull(GameEngine.Act(g, 1, GameAction.Liar(), now));
            Assert.AreEqual(v, g.Version, "a rejected action doesn't bump the version");
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(0), now));
            Assert.AreEqual(v + 1, g.Version, "an accepted action bumps the version");

            g.Over = true;
            Assert.AreEqual(Errors.GameOver, GameEngine.Act(g, 0, GameAction.Play(0), now));
            Assert.IsFalse(GameEngine.Tick(g, now + 100000), "nothing ticks after the game is over");
        }

        [Test]
        public void Botify_LastHuman_TheHouseWins()
        {
            var g = GameEngine.Create(GameMode.Deck, TestUtil.Seats(1), 0, new Random(3));
            GameEngine.Botify(g, 0, 50);
            Assert.IsTrue(g.Over);
            Assert.AreEqual(Phase.Over, g.Phase);
            Assert.AreEqual(-1, g.Result.Winner);
            Assert.AreEqual("The House", g.Result.Name);
            Assert.AreEqual("The House wins.", g.Message);
            Assert.AreEqual(FxKind.End, g.Fx.Kind);
        }

        [Test]
        public void Botify_OnTheirTurn_BotActsAfterShortDelay()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 11, out long now);
            Assert.AreEqual(Phase.Turn, g.Phase);
            Assert.AreEqual(0, g.Turn);
            GameEngine.Botify(g, 0, now);
            Assert.AreEqual("P1 🤖", g.Players[0].Name);
            Assert.AreEqual(Content.Bots[0].Bluff, g.Players[0].Bluff);
            Assert.AreEqual(WaitKind.Bot, g.Wait.Kind);
            Assert.AreEqual(now + Timing.BotifyDelay, g.Wait.At);
            Assert.AreEqual(Errors.NotInHand, GameEngine.Act(g, 0, GameAction.Play(0), now), "the human no longer controls the seat");
            Assert.IsTrue(GameEngine.Tick(g, now + Timing.BotifyDelay));
            Assert.IsNotNull(g.Deck.Last, "the bot played");
            Assert.AreEqual(0, g.Deck.Last.Pid);
        }

        [Test]
        public void Botify_IgnoresBotsAndBadSeats()
        {
            var g = GameEngine.Create(GameMode.Poker, TestUtil.Seats(1), 0, new Random(3));
            int v = g.Version;
            GameEngine.Botify(g, 2, 0);
            GameEngine.Botify(g, 9, 0);
            GameEngine.Botify(g, -1, 0);
            Assert.AreEqual(v, g.Version);
            Assert.AreEqual("Madame Vex", g.Players[2].Name);
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void SameSeed_SameGame(GameMode mode)
        {
            Assert.AreEqual(RunTrace(mode, 4242), RunTrace(mode, 4242));
            Assert.AreNotEqual(RunTrace(mode, 4242), RunTrace(mode, 4243), "different seeds should give different games");
        }

        static string RunTrace(GameMode mode, int seed)
        {
            var g = GameEngine.Create(mode, TestUtil.Seats(1), 0, new Random(seed));
            var humanRng = new Random(seed);
            var trace = new System.Text.StringBuilder();
            long now = 0;
            while (!g.Over && now < 2000000)
            {
                now += 100;
                if (g.Phase == Phase.Turn && g.Turn == 0 && g.Players[0].Alive)
                {
                    GameAction a;
                    if (mode == GameMode.Deck)
                        a = g.Players[0].Hand.Count == 0 || (g.Deck.Last != null && g.Deck.Last.Pid != 0 && humanRng.Next(2) == 0)
                            ? GameAction.Liar() : GameAction.Play(0);
                    else
                        a = g.Poker.AllIn >= 0 ? GameAction.Match() : humanRng.Next(3) == 0 ? GameAction.Fold() : GameAction.Call();
                    GameEngine.Act(g, 0, a, now);
                }
                if (GameEngine.Tick(g, now)) trace.Append(now).Append(':').Append(g.Message).Append('\n');
            }
            trace.Append(g.Result?.Name);
            return trace.ToString();
        }

        [Test]
        public void View_IsASnapshot()
        {
            var g = TestUtil.Start(GameMode.Deck, 2, 0, 21, out long now);
            var before = GameEngine.View(g, 0);
            var handBefore = new List<Card>(before.Hand);
            Assert.IsNull(GameEngine.Act(g, 0, GameAction.Play(0, 1), now));
            Assert.IsTrue(TestUtil.SameCards(handBefore, before.Hand), "old view's hand changed");
            Assert.AreEqual(5, before.Players[0].Cards);
            Assert.IsNull(before.Deck.Last);
            var after = GameEngine.View(g, 0);
            Assert.AreEqual(3, after.Hand.Count);
            Assert.AreEqual(2, after.Deck.Last.N);
        }

        [Test]
        public void View_SeatSeesOwnHandOnly_SpectatorSeesNone()
        {
            var g = TestUtil.Start(GameMode.Poker, 4, 0, 8, out long now);
            for (int s = 0; s < 4; s++)
            {
                var v = GameEngine.View(g, s);
                Assert.AreEqual(s, v.Me);
                Assert.IsTrue(TestUtil.SameCards(g.Players[s].Hand, v.Hand));
                Assert.AreEqual(s == 0, v.MyTurn);
                Assert.AreEqual(0, v.Poker.Board.Count, "board is face down pre-flop");
                Assert.AreEqual(4, v.Poker.Pot);
                ViewChecks.AssertNoLeak(g, v, s);
            }
            var tv = GameEngine.View(g, -1);
            Assert.AreEqual(-1, tv.Me);
            Assert.IsNull(tv.Hand);
            Assert.IsFalse(tv.MyTurn);
            Assert.AreEqual(2, tv.Players[3].Cards, "spectators see card counts");
        }

        /// <summary>
        /// Structural guard for "views never leak other hands": walks every type reachable from GameView and
        /// lists each field that can hold a Card. If someone adds a card field (say, to PlayerView), this fails.
        /// Also makes sure no secret-bearing state type (Player, Gun, PokerState, ...) is reachable.
        /// </summary>
        [Test]
        public void ViewTypes_ExposeCardsOnlyInAllowedFields()
        {
            var allowed = new HashSet<string>
            {
                "GameView.Hand",      // your own hand
                "PokerView.Board",    // face-up community cards
                "DeckView.Table",     // the round's table card (K/Q/A)
                "Scene.Cards",        // deck reveal: the accused's played cards
                "Scene.Table",
                "Scene.Board",        // showdown: full board
                "ShowdownRow.Hand",   // showdown: hands still in
            };
            var forbidden = new HashSet<Type>
            {
                typeof(Game), typeof(Player), typeof(Gun), typeof(PokerState), typeof(DeckState), typeof(LastPlay),
                typeof(ScheduledWait), typeof(Pull), typeof(Random), typeof(VoiceLines),
            };
            var found = new HashSet<string>();
            var seen = new HashSet<Type>();
            var stack = new Stack<Type>();
            stack.Push(typeof(GameView));
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                if (!seen.Add(t)) continue;
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    var elem = ElementType(f.FieldType);
                    Assert.IsFalse(forbidden.Contains(elem), $"{t.Name}.{f.Name} exposes {elem.Name}");
                    if (elem == typeof(Card)) found.Add($"{t.Name}.{f.Name}");
                    else if (elem.Namespace == typeof(Game).Namespace && !elem.IsEnum) stack.Push(elem);
                }
            }
            CollectionAssert.AreEquivalent(allowed, found);
        }

        static Type ElementType(Type t)
        {
            if (t.IsArray) return t.GetElementType();
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return t.GetGenericArguments()[0];
            return t;
        }
    }
}
