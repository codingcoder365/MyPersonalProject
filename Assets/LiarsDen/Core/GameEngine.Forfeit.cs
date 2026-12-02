using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    public static partial class GameEngine
    {
        /// <summary>Public departure after reconnect grace. No AI replaces a humans-only seat.</summary>
        public static bool Forfeit(Game game, int pid, long now) => Forfeit(game, new[] { pid }, now);

        /// <summary>Apply simultaneous expired departures atomically, before deciding who remains.</summary>
        public static bool Forfeit(Game g, IList<int> seats, long now)
        {
            if (g == null || g.Over || seats == null) return false;
            int unfinishedClaim = (g.Phase == Phase.Turn || g.Wait != null &&
                (g.Wait.Kind == WaitKind.Turn || g.Wait.Kind == WaitKind.Bot)) ? EmptyHandClaim(g) : -1;
            var departed = new HashSet<int>();
            foreach (int id in seats)
            {
                if (id < 0 || id >= g.Players.Length) continue;
                var p = g.Players[id];
                if (!p.Participating || !p.Alive || !departed.Add(id)) continue;
                p.Alive = false;
                p.OutRound = Math.Max(1, g.RoundNumber);
                p.Hand.Clear();
                if (g.Poker != null)
                {
                    g.Poker.Folded[id] = true;
                    g.Poker.Queue.RemoveAll(x => x == id);
                }
            }
            if (departed.Count == 0) return false;
            if (g.Deck != null && departed.Contains(g.Deck.RoundWinner)) g.Deck.RoundWinner = -1;
            g.Now = now;
            g.Version++;
            if (CheckOver(g)) return true;

            // A final claimant who leaves before the decision cannot win that round, nor leave
            // the next player choosing against a dead seat. Already-revealed calls keep their queue.
            if (unfinishedClaim >= 0 && departed.Contains(unfinishedClaim))
            {
                g.Scene = null;
                g.Deck.Last = null;
                g.Turn = NextAlive(g, unfinishedClaim);
                g.Message = "The final claimant left the table. Dealing a fresh round.";
                Schedule(g, Timing.AllFold, WaitKind.Round);
                g.Wait.Starter = g.Turn;
                return true;
            }

            // A departing victim cannot later receive the already-scheduled hidden pull outcome.
            if (g.Scene != null && g.Scene.Kind == SceneKind.Pull && departed.Contains(g.Scene.Pid))
            {
                g.Wait = null;
                NextPull(g);
                return true;
            }
            if (g.Wait != null && g.Wait.Kind == WaitKind.Round && departed.Contains(g.Wait.Starter))
                g.Wait.Starter = NextAlive(g, g.Wait.Starter);

            // A departure can end the betting even when the current player stayed connected.
            // Resolve an uncontested hand before that player gets another action. Already-public
            // showdown/pull waits retain their presentation and committed punishment queue.
            if (g.Mode == GameMode.Poker && g.Poker != null &&
                (g.Phase == Phase.Turn || g.Wait != null && (g.Wait.Kind == WaitKind.Turn || g.Wait.Kind == WaitKind.Bot)) &&
                ActiveIds(g).Count <= 1)
            {
                g.Wait = null;
                PokerNext(g);
                return true;
            }

            if (departed.Contains(g.Turn))
            {
                if (g.Phase == Phase.Turn)
                {
                    g.Wait = null;
                    if (g.Mode == GameMode.Poker && g.Poker != null) PokerNext(g);
                    else { g.Turn = NextAlive(g, g.Turn); BeginTurn(g); }
                }
                else if (g.Wait != null && (g.Wait.Kind == WaitKind.Turn || g.Wait.Kind == WaitKind.Bot))
                {
                    if (g.Mode == GameMode.Poker && g.Poker != null) g.Wait.Kind = WaitKind.PokerNext;
                    else { g.Turn = NextAlive(g, g.Turn); g.Wait.Kind = WaitKind.Turn; }
                }
            }
            return true;
        }
    }
}
