using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    /// <summary>
    /// C# port of reference/web-prototype/public/engine.js: a pure, deterministic (given the RNG) state machine.
    /// <list type="bullet">
    /// <item><see cref="Create"/> makes a game; bots fill the empty seats.</item>
    /// <item><see cref="Act"/> applies a human's action; returns null or an error string.</item>
    /// <item><see cref="Tick"/> advances scheduled waits (bot thinking, reveals, the revolver). Call every frame or every 100 ms.</item>
    /// <item><see cref="View"/> returns only what one seat may see (seat -1 = spectator / TV).</item>
    /// <item><see cref="Botify"/> hands a disconnected human's seat to a bot.</item>
    /// </list>
    /// Times are milliseconds on any monotonic clock the caller likes.
    /// </summary>
    public static partial class GameEngine
    {
        // ---------- public contract ----------

        /// <summary>
        /// Create a game. <paramref name="humans"/> take seats 0..n-1 (max 4); bots fill the rest by default.
        /// With <paramref name="fillBots"/> false, at least two humans are required and other slots stay inactive.
        /// Pass a seeded <paramref name="rng"/> for deterministic games (tests, replays).
        /// </summary>
        public static Game Create(GameMode mode, IList<HumanSeat> humans, long now, Random rng = null, bool fillBots = true, DeckRule deckRule = DeckRule.Standard, int maxPlayCards = 3)
        {
            if (!Enum.IsDefined(typeof(DeckRule), deckRule)) throw new ArgumentOutOfRangeException(nameof(deckRule));
            if (maxPlayCards != 3 && maxPlayCards != 5) throw new ArgumentOutOfRangeException(nameof(maxPlayCards));
            rng = rng ?? new Random();
            var players = new List<Player>(4);
            int count = humans == null ? 0 : Math.Min(4, humans.Count);
            if (!fillBots && count < 2) throw new ArgumentException("A humans-only table needs at least two players.", nameof(humans));
            for (int i = 0; i < count; i++)
            {
                var h = humans[i];
                players.Add(new Player
                {
                    Pid = i, Name = h.Name, Emoji = h.Emoji, Human = true, Key = h.Key,
                    Bluff = 0, Suspicion = 0, Lines = Content.HumanLines,
                });
            }
            int b = 0;
            while (players.Count < 4)
            {
                if (!fillBots)
                {
                    players.Add(new Player { Pid = players.Count, Participating = false, Alive = false, Name = "", Emoji = "", Lines = Content.HumanLines });
                    continue;
                }
                var bot = Content.Bots[b++ % Content.Bots.Length];
                players.Add(new Player
                {
                    Pid = players.Count, Name = bot.Name, Emoji = bot.Emoji, Human = false, Key = null,
                    Bluff = bot.Bluff, Suspicion = bot.Suspicion, Lines = bot.Lines,
                });
            }
            foreach (var p in players)
            {
                if (!p.Participating) continue;
                p.Alive = true;
                p.Gun = new Gun { Bullet = rng.Next(6), Shots = 0 };
                p.Hand = new List<Card>();
                p.TruthPlayed = 0;
                p.CowardUsed = false;
            }

            var g = new Game
            {
                Mode = mode,
                DeckRule = mode == GameMode.Deck ? deckRule : DeckRule.Standard,
                MaxPlayCards = mode == GameMode.Deck ? maxPlayCards : 3,
                Players = players.ToArray(),
                Rng = rng,
                Now = now,
            };
            g.House = Pick(rng, Content.HouseLines);
            g.Wait = new ScheduledWait { At = now + Timing.Round, Kind = WaitKind.Round, Starter = rng.Next(fillBots ? 4 : count) };
            return g;
        }

        /// <summary>A disconnected human's seat becomes a bot (name gets " 🤖") so the game never stalls.</summary>
        public static void Botify(Game g, int pid, long now)
        {
            g.Now = now;
            var p = PlayerAt(g, pid);
            if (p == null || !p.Human) return;
            var b = Content.Bots[pid % 3];
            p.Human = false;
            p.Name = p.Name + " 🤖";
            p.Lines = b.Lines;
            p.Bluff = b.Bluff;
            p.Suspicion = b.Suspicion;
            g.Version++;
            if (CheckOver(g)) return;
            if (g.Phase == Phase.Turn && g.Turn == pid && g.Wait == null)
                g.Wait = new ScheduledWait { At = now + Timing.BotifyDelay, Kind = WaitKind.Bot };
        }

        /// <summary>Advance time. Runs at most one due step. Returns true if anything changed.</summary>
        public static bool Tick(Game g, long now)
        {
            g.Now = now;
            if (g.Over || g.Wait == null || now < g.Wait.At) return false;
            var w = g.Wait;
            g.Wait = null;
            Run(g, w);
            g.Version++;
            return true;
        }

        /// <summary>A human acts. Returns null on success, or an error string to show that player.</summary>
        public static string Act(Game g, int pid, GameAction a, long now)
        {
            g.Now = now;
            if (g.Over) return Errors.GameOver;
            var p = PlayerAt(g, pid);
            if (p == null || !p.Human || !p.Alive) return Errors.NotInHand;
            if (g.Phase != Phase.Turn || g.Turn != pid) return Errors.NotYourTurn;
            var err = Apply(g, pid, a);
            if (err == null) g.Version++;
            return err;
        }

        // ---------- core ----------

        static void Run(Game g, ScheduledWait w)
        {
            switch (w.Kind)
            {
                case WaitKind.Round:
                    if (g.Mode == GameMode.Deck) DeckRound(g, w.Starter);
                    else PokerRound(g, w.Starter);
                    return;
                case WaitKind.Bot:
                {
                    var p = g.Players[g.Turn];
                    if (!p.Alive) return;
                    var a = g.Mode == GameMode.Deck ? BotDeck(g, p) : BotPoker(g, p);
                    var err = Apply(g, p.Pid, a);
                    if (err != null)
                    {
                        // Safety net: never let a bot stall the table.
                        g.BotFallbacks++;
                        if (g.Mode == GameMode.Deck)
                            Apply(g, p.Pid, g.Deck.Last != null && g.Deck.Last.Pid != p.Pid ? GameAction.Liar() : GameAction.Play(0));
                        else
                            Apply(g, p.Pid, g.Poker.AllIn >= 0 ? GameAction.Match() : GameAction.Call());
                    }
                    return;
                }
                case WaitKind.Turn: BeginTurn(g); return;
                case WaitKind.DeckReveal: DeckReveal(g); return;
                case WaitKind.Pulls: NextPull(g); return;
                case WaitKind.PullResult: PullResult(g); return;
                case WaitKind.PullDone: PullDone(g); return;
                case WaitKind.PokerNext: PokerNext(g); return;
            }
        }

        static string Apply(Game g, int pid, GameAction a)
        {
            if (a == null || !Enum.IsDefined(typeof(ActionType), a.Type)) return Errors.BadAction;
            return g.Mode == GameMode.Deck ? DeckApply(g, pid, a) : PokerApply(g, pid, a);
        }

        internal static bool CheckOver(Game g)
        {
            if (g.Over) return true;
            int alive = 0, humans = 0;
            Player last = null;
            foreach (var p in g.Players)
            {
                if (!p.Alive) continue;
                alive++;
                last = p;
                if (p.Human) humans++;
            }
            if (alive <= 1 || humans == 0)
            {
                g.Over = true;
                g.Phase = Phase.Over;
                g.Wait = null;
                g.Scene = null;
                var w = alive == 1 ? last : null;
                g.Result = new GameResult
                {
                    Winner = w != null ? w.Pid : -1,
                    Name = w != null ? w.Name : "The House",
                    Emoji = w != null ? w.Emoji : "😈",
                };
                g.Message = w != null ? $"{w.Name} is the last sinner standing." : "The House wins.";
                PlayFx(g, FxKind.End);
                return true;
            }
            return false;
        }

        static void BeginTurn(Game g)
        {
            if (CheckOver(g)) return;
            g.Phase = Phase.Turn;
            var p = g.Players[g.Turn];
            if (!p.Human)
                g.Wait = new ScheduledWait
                {
                    At = g.Now + Timing.ThinkMin + (long)(g.Rng.NextDouble() * (Timing.ThinkMax - Timing.ThinkMin)),
                    Kind = WaitKind.Bot,
                };
        }

        // ---------- shared: the revolver ----------

        internal static void NextPull(Game g)
        {
            g.Scene = null;
            while (g.Pulls.Count > 0 && !g.Players[g.Pulls[0].Pid].Alive) g.Pulls.RemoveAt(0);
            if (CheckOver(g)) return;
            if (g.Pulls.Count == 0)
            {
                var a = g.After;
                if (a.Kind == GameMode.Deck) DeckRound(g, g.Players[a.From].Alive ? a.From : NextAlive(g, a.From));
                else PokerRound(g, NextAlive(g, a.From));
                return;
            }
            var pl = g.Pulls[0];
            g.Pulls.RemoveAt(0);
            var p = g.Players[pl.Pid];
            string odds;
            if (g.Mode == GameMode.Deck)
            {
                odds = $"1 in {6 - p.Gun.Shots}";
                g.PullDead = p.Gun.Shots == p.Gun.Bullet;
            }
            else
            {
                int b = pl.Bullets;
                string jam = b >= 8 ? ", jams 5% of the time" : "";
                odds = $"{b} of 8 loaded{jam}";
                g.PullDead = g.Rng.NextDouble() < (b >= 8 ? 0.95 : b / 8.0);
            }
            g.PullFull = g.Mode == GameMode.Poker && pl.Bullets >= 8;
            g.Scene = new Scene { Id = ++g.SceneId, Kind = SceneKind.Pull, Pid = p.Pid, Why = pl.Why, Odds = odds, Stage = PullStage.Spin };
            g.Message = $"{p.Name} picks up the revolver…";
            PlayFx(g, FxKind.Spin);
            Schedule(g, Timing.Spin + (long)(g.Rng.NextDouble() * Timing.SpinJitter), WaitKind.PullResult);
        }

        internal static void PullResult(Game g)
        {
            var s = g.Scene;
            var p = g.Players[s.Pid];
            bool dead = g.PullDead;
            s.Stage = PullStage.Result;
            s.Dead = dead;
            s.Jam = g.PullFull && !dead;
            s.Line = dead ? Pick(g.Rng, Content.DeathLines) : "";
            if (dead)
            {
                p.Alive = false;
                p.OutRound = Math.Max(1, g.RoundNumber);
                p.Hand = new List<Card>();
                PlayFx(g, FxKind.Bang);
                g.Message = $"{p.Name} is dead.";
            }
            else
            {
                if (g.Mode == GameMode.Deck) p.Gun.Shots++;
                p.ShotsSurvived++;
                PlayFx(g, FxKind.Click);
                g.Message = $"{p.Name} survives.";
            }
            Schedule(g, Timing.Result, WaitKind.PullDone);
        }

        internal static void PullDone(Game g)
        {
            var s = g.Scene;
            var p = g.Players[s.Pid];
            g.Scene = null;
            if (!s.Dead) Say(g, p.Pid, Pick(g.Rng, p.Lines.Survive));
            Schedule(g, Timing.Gap, WaitKind.Pulls);
        }

        // ---------- helpers ----------

        static Player PlayerAt(Game g, int pid) => pid >= 0 && pid < g.Players.Length ? g.Players[pid] : null;

        internal static int NextAlive(Game g, int i)
        {
            int j = i;
            for (int k = 0; k < 4; k++)
            {
                j = (j + 1) % 4;
                if (g.Players[j].Alive) return j;
            }
            return i;
        }

        static void Say(Game g, int pid, string text) => g.Bubbles[pid] = new Bubble { Text = text, N = ++g.BubbleCounter };

        static void PlayFx(Game g, FxKind kind) => g.Fx = new FxEvent { Kind = kind, N = ++g.FxCounter };

        static void Schedule(Game g, long ms, WaitKind kind)
        {
            g.Wait = new ScheduledWait { At = g.Now + ms, Kind = kind };
            g.Phase = Phase.Busy;
        }

        static T Pick<T>(Random rng, IReadOnlyList<T> a) => a[rng.Next(a.Count)];

        static void Shuffle<T>(Random rng, IList<T> a)
        {
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var t = a[i];
                a[i] = a[j];
                a[j] = t;
            }
        }

        /// <summary>Removes and returns the first n items (JS <c>splice(0, n)</c>).</summary>
        static List<Card> Take(List<Card> deck, int n)
        {
            n = Math.Min(n, deck.Count);
            var taken = deck.GetRange(0, n);
            deck.RemoveRange(0, n);
            return taken;
        }
    }
}
