using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>Public room-local score identity. Contains no connection, Steam or reconnect credentials.</summary>
    public sealed class ScoreEntry
    {
        static readonly IReadOnlyList<string> NoAwards = Array.AsReadOnly(new string[0]);

        public int Id { get; }
        public string Name { get; }
        public string Emoji { get; }
        public int Wins { get; }
        public bool Human { get; }
        /// <summary>Placement points: one for every opponent outlasted in each finished game.</summary>
        public int Points { get; }
        /// <summary>Room awards currently held, e.g. "Eagle Eye ×3". Public only after completed games.</summary>
        public IReadOnlyList<string> Awards { get; }

        public ScoreEntry(int id, string name, string emoji, int wins, bool human)
            : this(id, name, emoji, wins, human, 0, null) { }

        public ScoreEntry(int id, string name, string emoji, int wins, bool human, int points, IReadOnlyList<string> awards)
        {
            Id = id; Name = name; Emoji = emoji; Wins = wins; Human = human;
            Points = Math.Max(0, points);
            Awards = awards ?? NoAwards;
        }
    }

    /// <summary>
    /// Room lifetime ledger; completed matches are recorded once, outside the rules engine. Ranks by placement points
    /// (one per opponent outlasted; players knocked out in the same round tie), then wins. Awards come from host-only
    /// match statistics and are published only with a completed match.
    /// </summary>
    internal sealed class SessionScores
    {
        internal const int MaxPublicRows = 64;
        /// <summary>Most points a single seat can earn in one match (four seats: outlast three).</summary>
        internal const int MaxPointsPerMatch = 3;
        // A public bot-avatar identity can own several takeovers in the same match.
        internal const int MaxPointsPerIdentityPerMatch = 4 * MaxPointsPerMatch;
        internal const int MaxAwardsPerRow = 5;

        sealed class Entry
        {
            public int Id, Wins, Points, Lies, GoodCalls, BadCalls, Survived, AllIns;
            public string Name, Emoji;
            public bool Human;
        }

        /// <summary>Award title, what it counts, and how to read it from an entry.</summary>
        static readonly (string Title, Func<Entry, int> Value)[] AwardKinds =
        {
            ("Smooth Talker", e => e.Lies),       // lies that got past the table
            ("Eagle Eye", e => e.GoodCalls),      // LIAR calls that caught a liar
            ("Nine Lives", e => e.Survived),      // shots/pulls survived
            ("High Roller", e => e.AllIns),       // Poker all-ins
            ("Wrongful Accuser", e => e.BadCalls) // LIAR calls on an honest play
        };

        readonly Dictionary<string, Entry> identities = new Dictionary<string, Entry>(StringComparer.Ordinal);
        readonly Entry[] seats = new Entry[4];
        IReadOnlyList<ScoreEntry> snapshot = Array.AsReadOnly(new ScoreEntry[0]);
        Game current;
        bool recorded;
        int nextId;
        public int Matches { get; private set; }
        public IReadOnlyList<ScoreEntry> Rows => snapshot;

        public void Begin(Game game, string[] keys)
        {
            current = game; recorded = false;
            Array.Clear(seats, 0, seats.Length);
            for (int i = 0; i < game.Players.Length; i++)
            {
                var player = game.Players[i];
                if (!player.Participating) continue;
                string key = player.Human ? keys[i] : "bot:" + player.Emoji;
                seats[i] = Identity(key, player.Name, player.Emoji, player.Human);
            }
            Snapshot();
        }

        public bool Record(Game game)
        {
            if (game == null || !ReferenceEquals(game, current) || recorded || !game.Over || game.Result == null) return false;
            recorded = true;
            if (Matches < int.MaxValue) Matches++;
            Entry winner;
            int seat = game.Result.Winner;
            if (seat < 0) winner = Identity("house", "The House", "😈", false);
            else if (seat < seats.Length && game.Players[seat].Participating) winner = Owner(game, seat);
            else winner = null;
            if (winner != null && winner.Wins < int.MaxValue) winner.Wins++;

            // Placement points: one per opponent you outlasted. Survivors outlast everyone eliminated;
            // eliminated players outlast only those who went out in an earlier round, so same-round exits tie.
            int participants = 0;
            foreach (var p in game.Players) if (p.Participating) participants++;
            for (int i = 0; i < game.Players.Length && i < seats.Length; i++)
            {
                var p = game.Players[i];
                if (!p.Participating || seats[i] == null) continue;
                int outlasted = 0;
                foreach (var other in game.Players)
                {
                    if (other == p || !other.Participating || other.Alive) continue;
                    if (p.Alive || other.OutRound < p.OutRound) outlasted++;
                }
                var owner = Owner(game, i);
                owner.Points = Add(owner.Points, Math.Min(MaxPointsPerMatch, outlasted));
                owner.Lies = Add(owner.Lies, Math.Max(0, p.LiesTold - p.LiesCaught));
                owner.GoodCalls = Add(owner.GoodCalls, p.GoodCalls);
                owner.BadCalls = Add(owner.BadCalls, p.BadCalls);
                owner.Survived = Add(owner.Survived, p.ShotsSurvived);
                owner.AllIns = Add(owner.AllIns, p.AllIns);
            }
            // When every human is out, The House takes the winner's share.
            if (seat < 0 && winner != null) winner.Points = Add(winner.Points, Math.Min(MaxPointsPerMatch, participants - 1));
            Snapshot();
            return true;
        }

        /// <summary>A bot takeover scores for its public bot avatar, not the disconnected human identity.</summary>
        Entry Owner(Game game, int seat)
        {
            var player = game.Players[seat];
            return !player.Human && seats[seat] != null && seats[seat].Human
                ? Identity("bot:" + player.Emoji, player.Name, player.Emoji, false) : seats[seat];
        }

        static int Add(int a, int b) => b <= 0 ? a : a > int.MaxValue - b ? int.MaxValue : a + b;

        Entry Identity(string key, string name, string emoji, bool human)
        {
            if (key == null) throw new ArgumentException("Score identity must be room-owned.");
            if (!identities.TryGetValue(key, out var entry))
            {
                entry = new Entry { Id = ++nextId };
                identities.Add(key, entry);
            }
            entry.Name = name; entry.Emoji = emoji; entry.Human = human;
            return entry;
        }

        void Snapshot()
        {
            var ranked = new List<Entry>(identities.Values);
            ranked.Sort((a, b) =>
            {
                int points = b.Points.CompareTo(a.Points);
                if (points != 0) return points;
                int wins = b.Wins.CompareTo(a.Wins);
                return wins != 0 ? wins : a.Id.CompareTo(b.Id);
            });

            // Each award goes to the human with the highest count (ties: whoever ranks higher, then joined first).
            var awards = new Dictionary<Entry, List<string>>();
            foreach (var (title, value) in AwardKinds)
            {
                Entry best = null;
                foreach (var entry in ranked)
                    if (entry.Human && value(entry) > 0 && (best == null || value(entry) > value(best))) best = entry;
                if (best == null) continue;
                if (!awards.TryGetValue(best, out var list)) awards[best] = list = new List<string>();
                if (list.Count < MaxAwardsPerRow) list.Add(title + " ×" + value(best));
            }

            var rows = new List<ScoreEntry>(Math.Min(ranked.Count, MaxPublicRows));
            // Keep wire/UI growth bounded; internal identities retain every score for this room lifetime.
            foreach (var entry in ranked)
            {
                if (rows.Count == MaxPublicRows) break;
                awards.TryGetValue(entry, out var held);
                rows.Add(new ScoreEntry(entry.Id, entry.Name, entry.Emoji, entry.Wins, entry.Human, entry.Points,
                    held == null ? null : held.AsReadOnly()));
            }
            snapshot = rows.AsReadOnly();
        }
    }
}
