using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    // ---------- Liar's Poker: Hold'em with bullets ----------
    public static partial class GameEngine
    {
        /// <summary>A fresh, ordered 52-card deck (engine.js <c>newDeck</c>).</summary>
        internal static List<Card> NewDeck()
        {
            var d = new List<Card>(52);
            for (int s = 0; s < 4; s++)
                for (int r = 2; r <= 14; r++)
                    d.Add(new Card(r, s));
            return d;
        }

        /// <summary>Seats alive and not folded, in seat order.</summary>
        static List<int> ActiveIds(Game g)
        {
            var ids = new List<int>(4);
            foreach (var p in g.Players)
                if (p.Alive && !g.Poker.Folded[p.Pid]) ids.Add(p.Pid);
            return ids;
        }

        static List<int> OrderFrom(int start, List<int> ids)
        {
            var o = new List<int>(4);
            for (int k = 0; k < 4; k++)
            {
                int j = (start + k) % 4;
                if (ids.Contains(j)) o.Add(j);
            }
            return o;
        }

        internal static void PokerRound(Game g, int starter)
        {
            var deck = NewDeck();
            Shuffle(g.Rng, deck);
            var ph = new PokerState { Deck = deck, Board = new List<Card>(), Shown = 0, Stage = 0, AllIn = -1, Starter = starter };
            g.Poker = ph;
            g.RoundNumber++;
            foreach (var p in g.Players)
            {
                p.Hand = p.Alive ? Take(deck, 2) : new List<Card>();
                if (p.Alive)
                {
                    ph.Bets[p.Pid] = 1;
                    ph.Folded[p.Pid] = false;
                }
            }
            ph.Board = Take(deck, 5);
            g.House = Pick(g.Rng, Content.HouseLines);
            g.Scene = null;
            ph.Queue = OrderFrom(starter, ActiveIds(g));
            g.Message = "Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.";
            PlayFx(g, FxKind.Deal);
            PokerNext(g);
        }

        internal static void PokerNext(Game g)
        {
            var ph = g.Poker;
            if (ActiveIds(g).Count <= 1)
            {
                PokerShow(g);
                return;
            }
            ph.Queue.RemoveAll(id => ph.Folded[id] || !g.Players[id].Alive);
            if (ph.Queue.Count == 0)
            {
                if (ph.AllIn >= 0 || ph.Stage >= 3)
                {
                    PokerShow(g);
                    return;
                }
                ph.Stage++;
                ph.Shown = Content.ShownByStage[ph.Stage];
                g.Message = $"{Content.Stages[ph.Stage]}. Call or fold.";
                PlayFx(g, FxKind.Deal);
                ph.Queue = OrderFrom(ph.Starter, ActiveIds(g));
                g.Turn = ph.Queue[0];
                Schedule(g, Timing.Stage, WaitKind.Turn);
                return;
            }
            g.Turn = ph.Queue[0];
            BeginTurn(g);
        }

        static string PokerApply(Game g, int pid, GameAction a)
        {
            var ph = g.Poker;
            var p = g.Players[pid];
            string who = p.Name;
            var t = a.Type;
            if (ph.Folded[pid]) return Errors.AlreadyFolded;
            if (t == ActionType.Switch)
            {
                if (ph.Switched[pid] || ph.AllIn >= 0 || ph.Stage > 1) return Errors.CantSwitch;
                if (a.Index != 0 && a.Index != 1) return Errors.BadAction;
                p.Hand[a.Index] = ph.Deck[ph.Deck.Count - 1];
                ph.Deck.RemoveAt(ph.Deck.Count - 1);
                ph.Switched[pid] = true;
                Say(g, pid, "Switch!");
                PlayFx(g, FxKind.Card);
                g.Message = $"{who} swapped a card.";
                return null; // switching doesn't end your turn
            }
            if (ph.AllIn >= 0)
            {
                if (t != ActionType.Match && t != ActionType.Fold && t != ActionType.Coward) return Errors.AllInMatchOrFold;
            }
            else if (t != ActionType.Call && t != ActionType.Fold && t != ActionType.Coward && t != ActionType.AllIn) return Errors.BadAction;
            if (t == ActionType.Coward && p.CowardUsed) return Errors.CowardUsed;

            if (ph.Queue.Count > 0) ph.Queue.RemoveAt(0);
            switch (t)
            {
                case ActionType.Call:
                    ph.Bets[pid] = Math.Min(8, ph.Bets[pid] + 1);
                    Say(g, pid, p.Human ? "Call." : Pick(g.Rng, Content.PokerCallLines));
                    PlayFx(g, FxKind.Bid);
                    g.Message = $"{who} called. {ph.Bets[pid]} bullets riding.";
                    break;
                case ActionType.Fold:
                {
                    ph.Folded[pid] = true;
                    Say(g, pid, p.Human ? "I fold." : Pick(g.Rng, Content.PokerFoldLines));
                    PlayFx(g, FxKind.Card);
                    int b = ph.Bets[pid];
                    string plural = b == 1 ? "" : "s";
                    g.Message = $"{who} folded and will pull with {b} bullet{plural}.";
                    break;
                }
                case ActionType.Coward:
                    ph.Folded[pid] = true;
                    ph.Coward[pid] = true;
                    p.CowardUsed = true;
                    Say(g, pid, "Coward’s fold!");
                    PlayFx(g, FxKind.Card);
                    g.Message = $"{who} burned the one coward’s fold. No trigger this hand.";
                    break;
                case ActionType.AllIn:
                    ph.Bets[pid] = 8;
                    ph.AllIn = pid;
                    p.AllIns++;
                    Say(g, pid, "ALL IN.");
                    PlayFx(g, FxKind.Call);
                    g.Message = $"{who} went all in with 8 bullets! Everyone else: match or fold.";
                    ph.Queue = OrderFrom((pid + 1) % 4, ActiveIds(g));
                    ph.Queue.Remove(pid);
                    break;
                case ActionType.Match:
                    ph.Bets[pid] = 8;
                    Say(g, pid, p.Human ? "I match." : Pick(g.Rng, Content.PokerMatchLines));
                    PlayFx(g, FxKind.Bid);
                    g.Message = $"{who} matched the all-in.";
                    break;
            }
            Schedule(g, Timing.Act, WaitKind.PokerNext);
            return null;
        }

        internal static void PokerShow(Game g)
        {
            var ph = g.Poker;
            var act = ActiveIds(g);
            var winners = act;
            var losers = new List<int>();
            if (act.Count > 1)
            {
                ph.Shown = 5;
                ph.Stage = 3;
                var sc = new Dictionary<int, HandScore>();
                foreach (int id in act)
                {
                    var cards = new List<Card>(g.Players[id].Hand);
                    cards.AddRange(ph.Board);
                    sc[id] = HandEvaluator.BestHand(cards);
                }
                HandScore top = sc[act[0]];
                foreach (int id in act) if (sc[id] > top) top = sc[id];
                winners = act.FindAll(id => sc[id] == top);
                losers = act.FindAll(id => !winners.Contains(id));
                var rows = new List<ShowdownRow>(act.Count);
                foreach (int id in act)
                    rows.Add(new ShowdownRow
                    {
                        Pid = id,
                        Hand = new List<Card>(g.Players[id].Hand),
                        Name = HandEvaluator.HandName(sc[id]),
                        Win = winners.Contains(id),
                    });
                g.Scene = new Scene
                {
                    Id = ++g.SceneId,
                    Kind = SceneKind.Showdown,
                    Board = new List<Card>(ph.Board),
                    Rows = rows,
                    Winners = new List<int>(winners),
                };
                PlayFx(g, FxKind.Truth);
                g.Message = "Showdown!";
            }
            else if (act.Count == 1) g.Message = $"Everyone else folded. {g.Players[act[0]].Name} takes the hand.";
            else g.Message = "Everyone folded."; // unreachable in practice; JS would throw here

            foreach (int id in winners)
                Say(g, id, g.Players[id].Human ? "Ha!" : Pick(g.Rng, Content.PokerWinLines));

            g.Pulls = new List<Pull>();
            foreach (var p in g.Players)
                if (p.Alive && ph.Bets[p.Pid] > 0 && ph.Folded[p.Pid] && !ph.Coward[p.Pid])
                    g.Pulls.Add(new Pull { Pid = p.Pid, Bullets = ph.Bets[p.Pid], Why = "folded" });
            foreach (int id in losers)
                g.Pulls.Add(new Pull { Pid = id, Bullets = ph.Bets[id], Why = "lost the showdown" });
            g.After = new AfterPulls { Kind = GameMode.Poker, From = ph.Starter };
            Schedule(g, act.Count > 1 ? Timing.Showdown : Timing.AllFold, WaitKind.Pulls);
        }

        /// <summary>
        /// Monte Carlo estimate of p's chance to win (ties count as wins) against everyone still in,
        /// dealing the unknown cards at random <paramref name="trials"/> times (engine.js <c>winProb</c>).
        /// </summary>
        internal static double WinProb(Game g, Player p, int trials)
        {
            var ph = g.Poker;
            var rng = g.Rng;
            int shown = ph.Shown;

            var known = new HashSet<Card>(p.Hand);
            for (int i = 0; i < shown; i++) known.Add(ph.Board[i]);
            var pool = new List<Card>(52);
            foreach (var c in NewDeck()) if (!known.Contains(c)) pool.Add(c);
            var poolArr = pool.ToArray();

            int opp = 0;
            foreach (int id in ActiveIds(g)) if (id != p.Pid) opp++;
            int need = opp * 2 + (5 - shown);

            int h = p.Hand.Count;
            var mine = new Card[h + 5];
            var theirs = new Card[7];
            for (int i = 0; i < h; i++) mine[i] = p.Hand[i];

            int wins = 0;
            for (int t = 0; t < trials; t++)
            {
                // Partial Fisher-Yates: shuffle just the cards we need into the front of the pool.
                for (int k = 0; k < need; k++)
                {
                    int j = k + rng.Next(poolArr.Length - k);
                    var x = poolArr[k];
                    poolArr[k] = poolArr[j];
                    poolArr[j] = x;
                }
                // Board = the shown cards + random cards for the rest. Opponents get pool[0..opp*2).
                int b = 0;
                for (int i = 0; i < shown; i++, b++) { mine[h + b] = ph.Board[i]; theirs[2 + b] = ph.Board[i]; }
                for (int k = opp * 2; k < need; k++, b++) { mine[h + b] = poolArr[k]; theirs[2 + b] = poolArr[k]; }

                int myScore = HandEvaluator.ScoreBest(mine, h + 5);
                bool ok = true;
                for (int o = 0; o < opp && ok; o++)
                {
                    theirs[0] = poolArr[o * 2];
                    theirs[1] = poolArr[o * 2 + 1];
                    if (HandEvaluator.ScoreBest(theirs, 7) > myScore) ok = false;
                }
                if (ok) wins++;
            }
            return (double)wins / trials;
        }

        static GameAction BotPoker(Game g, Player p)
        {
            var ph = g.Poker;
            int id = p.Pid;
            var rng = g.Rng;
            if (ph.AllIn < 0 && ph.Stage <= 1 && !ph.Switched[id])
            {
                int lo = p.Hand[0].Rank <= p.Hand[1].Rank ? 0 : 1;
                if (p.Hand[0].Rank != p.Hand[1].Rank && p.Hand[lo].Rank <= 8 && rng.NextDouble() < 0.6)
                    PokerApply(g, id, GameAction.Switch(lo));
            }
            int n = ph.Bets[id];
            double w = WinProb(g, p, 220);
            int act = ActiveIds(g).Count;
            double brave = 1 - p.Bluff * 0.35;
            if (ph.AllIn >= 0)
            {
                if ((1 - w) * 0.95 * brave < n / 8.0 + 0.1 + (rng.NextDouble() - 0.5) * 0.15) return GameAction.Match();
                if (!p.CowardUsed && w < 0.5) return GameAction.Coward();
                return GameAction.Fold();
            }
            if (ph.Stage >= 1 && ((w > 0.78 - p.Bluff * 0.1 && rng.NextDouble() < 0.45) || rng.NextDouble() < p.Bluff * 0.04))
                return GameAction.AllIn();
            double thresh = (1.0 / act) * (1.05 - p.Bluff * 0.5) * (1 - (n - 1) * 0.12) + (rng.NextDouble() - 0.5) * 0.12;
            if (w < thresh)
            {
                if (!p.CowardUsed && n >= 2 && w < 0.3) return GameAction.Coward();
                return GameAction.Fold();
            }
            return GameAction.Call();
        }
    }
}
