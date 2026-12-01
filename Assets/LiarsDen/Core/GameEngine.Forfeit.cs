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
            var departed = new HashSet<int>();
            foreach (int id in seats)
            {
                if (id < 0 || id >= g.Players.Length) continue;
                var p = g.Players[id];
                if (!p.Participating || !p.Alive || !departed.Add(id)) continue;
                p.Alive = false;
                p.Hand.Clear();
                if (g.Poker != null)
                {
                    g.Poker.Folded[id] = true;
                    g.Poker.Queue.RemoveAll(x => x == id);
                }
            }
            if (departed.Count == 0) return false;
            g.Now = now;
            g.Version++;
            if (CheckOver(g)) return true;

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
