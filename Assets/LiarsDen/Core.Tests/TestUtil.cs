using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LiarsDen.Core.Tests
{
    static class TestUtil
    {
        public static List<HumanSeat> Seats(int n)
        {
            var seats = new List<HumanSeat>();
            for (int i = 0; i < n; i++) seats.Add(new HumanSeat("P" + (i + 1), Content.Avatars[i], "key" + i));
            return seats;
        }

        /// <summary>Create a game, force who starts, and deal the first round. Returns with the starter's turn begun.</summary>
        public static Game Start(GameMode mode, int humans, int starter, int seed, out long now)
        {
            var g = GameEngine.Create(mode, Seats(humans), 0, new Random(seed));
            g.Wait.Starter = starter;
            now = Timing.Round;
            Assert.IsTrue(GameEngine.Tick(g, now), "first tick should deal");
            return g;
        }

        /// <summary>Advance the clock in 100 ms ticks until <paramref name="cond"/> holds.</summary>
        public static void TickUntil(Game g, ref long now, Func<Game, bool> cond, string what, int maxMs = 120000)
        {
            long end = now + maxMs;
            while (!cond(g))
            {
                if (now > end) Assert.Fail($"timed out waiting for: {what} (phase {g.Phase}, turn {g.Turn}, msg '{g.Message}')");
                now += 100;
                GameEngine.Tick(g, now);
            }
        }

        /// <summary>Human acts (must succeed), then time runs until someone's turn, a scene, or game over.</summary>
        public static void ActOk(Game g, ref long now, int seat, GameAction a)
        {
            Assert.AreEqual(seat, g.Turn, $"expected seat {seat}'s turn");
            var err = GameEngine.Act(g, seat, a, now);
            Assert.IsNull(err, $"seat {seat} {a}: {err}");
            TickUntil(g, ref now, x => x.Phase == Phase.Turn || x.Scene != null || x.Over, "next turn or scene");
        }

        /// <summary>Parse cards like "As Kh 10d 2c" (rank 2-10/T/J/Q/K/A, suit c/d/h/s).</summary>
        public static List<Card> Cards(string s)
        {
            var list = new List<Card>();
            foreach (var tok in s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string r = tok.Substring(0, tok.Length - 1).ToUpperInvariant();
                char su = char.ToLowerInvariant(tok[tok.Length - 1]);
                int rank;
                switch (r)
                {
                    case "T": rank = 10; break;
                    case "J": rank = 11; break;
                    case "Q": rank = 12; break;
                    case "K": rank = 13; break;
                    case "A": rank = 14; break;
                    default: rank = int.Parse(r); break;
                }
                int suit = "cdhs".IndexOf(su);
                Assert.That(suit, Is.GreaterThanOrEqualTo(0), "bad suit in " + tok);
                list.Add(new Card(rank, suit));
            }
            return list;
        }

        public static bool SameCards(List<Card> a, List<Card> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// Privacy checks for a view (the C# version of simulate.js's "view leaked a hand" check).
    /// In C# a PlayerView can't carry a hand at all (the type has no such field; see
    /// <see cref="EngineContractTests.ViewTypes_ExposeCardsOnlyInAllowedFields"/>), so this checks the
    /// fields that DO carry cards: they must hold only what this seat may see. Written with plain
    /// conditions because it runs millions of times.
    /// </summary>
    static class ViewChecks
    {
        static readonly HashSet<Card> Others = new HashSet<Card>();

        public static void AssertNoLeak(Game g, GameView v, int seat)
        {
            bool seated = seat >= 0 && seat < g.Players.Length;
            if (seated)
            {
                if (v.Hand == null) Fail(g, seat, "seated view has no hand");
                if (ReferenceEquals(v.Hand, g.Players[seat].Hand)) Fail(g, seat, "view shares the live hand list instead of copying it");
                if (!TestUtil.SameCards(v.Hand, g.Players[seat].Hand)) Fail(g, seat, "view hand differs from the seat's own hand");
            }
            else
            {
                if (v.Hand != null) Fail(g, seat, "spectator view includes a hand");
                if (v.MyTurn) Fail(g, seat, "spectator view says it's their turn");
            }

            for (int i = 0; i < g.Players.Length; i++)
                if (v.Players[i].Cards != g.Players[i].Hand.Count) Fail(g, seat, "card count mismatch");

            if (v.Poker != null)
            {
                var ph = g.Poker;
                if (v.Poker.Board.Count != ph.Shown) Fail(g, seat, "view shows face-down board cards");
                for (int i = 0; i < ph.Shown; i++) if (v.Poker.Board[i] != ph.Board[i]) Fail(g, seat, "board mismatch");

                // Poker cards are unique, so no card of another seat's hand may appear anywhere outside the scene.
                Others.Clear();
                for (int i = 0; i < g.Players.Length; i++) if (i != seat) Others.UnionWith(g.Players[i].Hand);
                if (v.Hand != null) foreach (var c in v.Hand) if (Others.Contains(c)) Fail(g, seat, "another player's card in my hand view");
                foreach (var c in v.Poker.Board) if (Others.Contains(c)) Fail(g, seat, "another player's card on the board view");
            }

            var s = v.Scene;
            if (s == null) return;
            switch (s.Kind)
            {
                case SceneKind.Pull:
                    if (s.Cards != null || s.Rows != null || s.Board != null) Fail(g, seat, "pull scene carries cards");
                    if (s.Stage == PullStage.Spin && (s.Dead || s.Jam || s.Line != null)) Fail(g, seat, "pull outcome visible during the spin");
                    break;
                case SceneKind.DeckReveal:
                    // Only the accused's played cards, which the reveal makes public.
                    if (!TestUtil.SameCards(s.Cards, g.Deck.Last.Cards)) Fail(g, seat, "deck reveal shows more than the last play");
                    if (s.Rows != null || s.Board != null) Fail(g, seat, "deck reveal carries poker data");
                    break;
                case SceneKind.Showdown:
                    // Only hands still in at the showdown.
                    foreach (var row in s.Rows)
                    {
                        if (g.Poker.Folded[row.Pid]) Fail(g, seat, "showdown reveals a folded hand");
                        if (!TestUtil.SameCards(row.Hand, g.Players[row.Pid].Hand)) Fail(g, seat, "showdown row hand mismatch");
                    }
                    break;
            }
        }

        static void Fail(Game g, int seat, string what)
            => Assert.Fail($"[{g.Mode}] view leak for seat {seat}: {what} (phase {g.Phase}, scene {g.Scene?.Kind.ToString() ?? "none"}, msg '{g.Message}')");
    }
}
