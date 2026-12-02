using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    // ---------- Liar's Deck ----------
    public static partial class GameEngine
    {
        static bool IsTruth(Game g, Card c) => c == g.Deck.Table || c.IsJoker;

        internal static void DeckRound(Game g, int starter)
        {
            var mix = DeckComposition.ForRound(g.DeckRule, g.Rng);
            var deck = new List<Card>(20);
            for (int i = 0; i < mix.Kings; i++) deck.Add(Card.King);
            for (int i = 0; i < mix.Queens; i++) deck.Add(Card.Queen);
            for (int i = 0; i < mix.Aces; i++) deck.Add(Card.Ace);
            for (int i = 0; i < mix.Jokers; i++) deck.Add(Card.Joker);
            Shuffle(g.Rng, deck);
            foreach (var p in g.Players)
            {
                p.Hand = p.Alive ? Take(deck, 5) : new List<Card>();
                p.TruthPlayed = 0;
            }
            g.Deck = new DeckState { Composition = mix, Table = Pick(g.Rng, Card.DeckTableCards), Last = null, Pile = 0, Claims = new int[4] };
            g.RoundNumber++;
            g.Turn = starter;
            g.House = Pick(g.Rng, Content.HouseLines);
            g.Scene = null;
            g.Message = $"New round. Everything played is supposedly {Names.DeckPlural(g.Deck.Table)}.";
            PlayFx(g, FxKind.Deal);
            BeginTurn(g);
        }

        // Only public card counts determine the final chance; never the claimed cards' truth.
        static int EmptyHandClaim(Game g)
        {
            if (g.Mode != GameMode.Deck || g.MaxPlayCards != 5 || g.Deck?.Last == null) return -1;
            int id = g.Deck.Last.Pid;
            if (id < 0 || id >= g.Players.Length || id == g.Turn) return -1;
            var player = g.Players[id];
            return player.Participating && player.Alive && player.Hand.Count == 0 ? id : -1;
        }

        /// <summary>Public emptied-hand claimant awaiting a decision, or -1. Does not inspect card identities.</summary>
        public static int FinalClaim(Game g) => g != null && !g.Over && g.Phase == Phase.Turn ? EmptyHandClaim(g) : -1;

        static string DeckApply(Game g, int pid, GameAction a)
        {
            var p = g.Players[pid];
            var d = g.Deck;
            int final = FinalClaim(g);
            if (a.Type == ActionType.Accept)
            {
                if (final < 0) return Errors.BadAction;
                d.RoundWinner = final;
                g.Message = $"{g.Players[final].Name} emptied their hand and wins the round.";
                Say(g, final, "First out!");
                g.Scene = null;
                Schedule(g, Timing.AllFold, WaitKind.Round);
                g.Wait.Starter = final;
                return null;
            }
            if (final >= 0 && a.Type != ActionType.Liar) return "Call liar or accept the round win.";
            if (a.Type == ActionType.Play)
            {
                if (a.Indices == null) return Errors.BadAction;
                // De-duplicate and keep only valid indices (JS: [...new Set(idx)].filter(...)).
                var idx = new List<int>(g.MaxPlayCards);
                foreach (int i in a.Indices)
                    if (i >= 0 && i < p.Hand.Count && !idx.Contains(i)) idx.Add(i);
                if (p.Hand.Count == 0) return Errors.OutOfCards;
                if (idx.Count < 1 || idx.Count > g.MaxPlayCards) return g.MaxPlayCards == 3 ? Errors.PlayOneToThree : "Play 1 to 5 cards.";
                idx.Sort((x, y) => y - x); // remove from the back so indices stay valid
                var cards = new List<Card>(idx.Count);
                foreach (int i in idx)
                {
                    cards.Add(p.Hand[i]);
                    p.Hand.RemoveAt(i);
                }
                foreach (var c in cards) if (IsTruth(g, c)) p.TruthPlayed++;
                if (cards.Exists(c => !IsTruth(g, c))) p.LiesTold++; // host-only stat for the room awards
                d.Last = new LastPlay { Pid = pid, Cards = cards };
                d.Pile += cards.Count;
                d.Claims[pid] += cards.Count;
                string claim = $"{cards.Count} {(cards.Count == 1 ? Names.DeckSingular(d.Table) : Names.DeckPlural(d.Table))}";
                g.Message = $"{p.Name} played {claim}. Allegedly.";
                Say(g, pid, p.Human ? $"{claim}." : (g.Rng.NextDouble() < 0.5 ? $"{claim}. {Pick(g.Rng, p.Lines.Play)}" : $"{claim}."));
                PlayFx(g, FxKind.Card);
                g.Turn = NextAlive(g, pid);
                Schedule(g, Timing.Act, WaitKind.Turn);
                return null;
            }
            if (a.Type == ActionType.Liar)
            {
                if (d.Last == null || d.Last.Pid == pid) return Errors.NothingToCall;
                var acc = g.Players[d.Last.Pid];
                Say(g, pid, p.Human ? "LIAR!" : Pick(g.Rng, p.Lines.Call));
                g.Message = $"{p.Name} calls liar on {acc.Name}!";
                PlayFx(g, FxKind.Call);
                g.Caller = pid;
                Schedule(g, Timing.Call, WaitKind.DeckReveal);
                return null;
            }
            return Errors.BadAction;
        }

        internal static void DeckReveal(Game g)
        {
            var d = g.Deck;
            var last = d.Last;
            int ci = g.Caller;
            bool lied = last.Cards.Exists(c => !IsTruth(g, c));
            int loser = lied ? last.Pid : ci;
            g.Scene = new Scene
            {
                Id = ++g.SceneId,
                Kind = SceneKind.DeckReveal,
                Accused = last.Pid,
                Caller = ci,
                Cards = new List<Card>(last.Cards),
                Truth = last.Cards.ConvertAll(c => IsTruth(g, c)),
                Table = d.Table,
                Lied = lied,
            };
            PlayFx(g, lied ? FxKind.Lie : FxKind.Truth);
            if (lied) { g.Players[last.Pid].LiesCaught++; g.Players[ci].GoodCalls++; }
            else g.Players[ci].BadCalls++;
            if (lied && !g.Players[last.Pid].Human) Say(g, last.Pid, Pick(g.Rng, g.Players[last.Pid].Lines.Caught));
            g.Pulls = new List<Pull> { new Pull { Pid = loser, Why = lied ? "got caught lying" : "called it wrong" } };
            bool firstOut = !lied && g.MaxPlayCards == 5 && g.Players[last.Pid].Participating &&
                g.Players[last.Pid].Alive && g.Players[last.Pid].Hand.Count == 0;
            if (firstOut)
            {
                d.RoundWinner = last.Pid;
                g.Message = $"{g.Players[last.Pid].Name} told the truth and wins the round. {g.Players[ci].Name} called it wrong.";
            }
            g.After = new AfterPulls { Kind = GameMode.Deck, From = firstOut ? last.Pid : loser };
            Schedule(g, Timing.Reveal, WaitKind.Pulls);
        }

        static GameAction BotDeck(Game g, Player p)
        {
            var d = g.Deck;
            var hand = p.Hand;
            var rng = g.Rng;
            if (d.Last != null && d.Last.Pid != p.Pid)
            {
                if (hand.Count == 0) return GameAction.Liar();
                int myTruth = p.TruthPlayed;
                foreach (var c in hand) if (IsTruth(g, c)) myTruth++;
                int others = 0;
                for (int i = 0; i < d.Claims.Length; i++) if (i != p.Pid) others += d.Claims[i];
                int maxP = d.Composition.Count(d.Table) + d.Composition.Jokers - myTruth; // Public full-deck truth budget, not the hidden remainder
                double pc;
                if (others > maxP) pc = 1;
                else
                {
                    pc = 0.16 + 0.13 * (d.Last.Cards.Count - 1) + 0.4 * ((double)others / Math.Max(1, maxP)) + p.Suspicion;
                    if (!hand.Exists(c => IsTruth(g, c))) pc += 0.2;
                    if (g.Players[d.Last.Pid].Hand.Count == 0) pc += 0.1;
                    pc = Math.Min(0.92, Math.Max(0.05, pc));
                }
                if (rng.NextDouble() < pc) return GameAction.Liar();
            }

            if (FinalClaim(g) >= 0) return GameAction.Accept();

            var ti = new List<int>();
            var li = new List<int>();
            for (int i = 0; i < hand.Count; i++) (IsTruth(g, hand[i]) ? ti : li).Add(i);
            List<int> pick;
            if (ti.Count > 0)
            {
                // An available honest play is the safe default. Never turn that group into a
                // lie by appending an unrelated card, particularly when it could finish a hand.
                Shuffle(rng, ti);
                int n = g.MaxPlayCards == 5 ? ti.Count : 1 + rng.Next(Math.Min(g.MaxPlayCards, ti.Count));
                pick = ti.GetRange(0, n);
            }
            else
            {
                // With no truthful card left, bluff modestly: one card usually, two more
                // often for bolder characters. Public survived-shot risk makes them cautious.
                // This uses no opponents' hidden cards and never the loaded chamber.
                Shuffle(rng, li);
                double twoCardChance = (0.1 + Math.Max(0, Math.Min(1, p.Bluff)) * 0.35) * (p.Gun.Shots >= 3 ? 0.5 : 1);
                int n = li.Count > 1 && rng.NextDouble() < twoCardChance ? 2 : 1;
                pick = li.GetRange(0, Math.Min(n, li.Count));
            }
            return GameAction.Play(pick.ToArray());
        }
    }
}
