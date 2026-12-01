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
            var deck = new List<Card>(20);
            for (int i = 0; i < 6; i++) deck.Add(Card.King);
            for (int i = 0; i < 6; i++) deck.Add(Card.Queen);
            for (int i = 0; i < 6; i++) deck.Add(Card.Ace);
            deck.Add(Card.Joker);
            deck.Add(Card.Joker);
            Shuffle(g.Rng, deck);
            foreach (var p in g.Players)
            {
                p.Hand = p.Alive ? Take(deck, 5) : new List<Card>();
                p.TruthPlayed = 0;
            }
            g.Deck = new DeckState { Table = Pick(g.Rng, Card.DeckTableCards), Last = null, Pile = 0, Claims = new int[4] };
            g.Turn = starter;
            g.House = Pick(g.Rng, Content.HouseLines);
            g.Scene = null;
            g.Message = $"New round. Everything played is supposedly {Names.DeckPlural(g.Deck.Table)}.";
            PlayFx(g, FxKind.Deal);
            BeginTurn(g);
        }

        static string DeckApply(Game g, int pid, GameAction a)
        {
            var p = g.Players[pid];
            var d = g.Deck;
            if (a.Type == ActionType.Play)
            {
                if (a.Indices == null) return Errors.BadAction;
                // De-duplicate and keep only valid indices (JS: [...new Set(idx)].filter(...)).
                var idx = new List<int>(3);
                foreach (int i in a.Indices)
                    if (i >= 0 && i < p.Hand.Count && !idx.Contains(i)) idx.Add(i);
                if (p.Hand.Count == 0) return Errors.OutOfCards;
                if (idx.Count < 1 || idx.Count > 3) return Errors.PlayOneToThree;
                idx.Sort((x, y) => y - x); // remove from the back so indices stay valid
                var cards = new List<Card>(idx.Count);
                foreach (int i in idx)
                {
                    cards.Add(p.Hand[i]);
                    p.Hand.RemoveAt(i);
                }
                foreach (var c in cards) if (IsTruth(g, c)) p.TruthPlayed++;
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
            if (lied && !g.Players[last.Pid].Human) Say(g, last.Pid, Pick(g.Rng, g.Players[last.Pid].Lines.Caught));
            g.Pulls = new List<Pull> { new Pull { Pid = loser, Why = lied ? "got caught lying" : "called it wrong" } };
            g.After = new AfterPulls { Kind = GameMode.Deck, From = loser };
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
                int maxP = 8 - myTruth; // 6 table cards + 2 jokers are truthful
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

            var ti = new List<int>();
            var li = new List<int>();
            for (int i = 0; i < hand.Count; i++) (IsTruth(g, hand[i]) ? ti : li).Add(i);
            List<int> pick;
            if (ti.Count > 0 && rng.NextDouble() > p.Bluff * 0.35)
            {
                Shuffle(rng, ti);
                pick = ti.GetRange(0, 1 + rng.Next(Math.Min(3, ti.Count)));
                if (li.Count > 0 && pick.Count < 3 && rng.NextDouble() < p.Bluff * 0.4) pick.Add(Pick(rng, li));
            }
            else
            {
                var all = new List<int>(hand.Count);
                for (int i = 0; i < hand.Count; i++) all.Add(i);
                Shuffle(rng, all);
                int n = rng.NextDouble() < 0.65 ? 1 : Math.Min(2, hand.Count);
                pick = all.GetRange(0, Math.Min(n, all.Count));
            }
            return GameAction.Play(pick.ToArray());
        }
    }
}
