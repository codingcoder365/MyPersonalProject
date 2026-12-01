using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>Public room-local score identity. Contains no connection, Steam or reconnect credentials.</summary>
    public sealed class ScoreEntry
    {
        public int Id { get; }
        public string Name { get; }
        public string Emoji { get; }
        public int Wins { get; }
        public bool Human { get; }
        public ScoreEntry(int id, string name, string emoji, int wins, bool human)
        { Id = id; Name = name; Emoji = emoji; Wins = wins; Human = human; }
    }

    /// <summary>Room lifetime ledger; completed matches are recorded once, outside the rules engine.</summary>
    internal sealed class SessionScores
    {
        internal const int MaxPublicRows = 64;
        sealed class Entry { public int Id, Wins; public string Name, Emoji; public bool Human; }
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
            else if (seat < seats.Length && game.Players[seat].Participating)
            {
                var player = game.Players[seat];
                // A bot takeover wins for its public bot avatar, not a disconnected human identity.
                winner = !player.Human && seats[seat] != null && seats[seat].Human
                    ? Identity("bot:" + player.Emoji, player.Name, player.Emoji, false) : seats[seat];
            }
            else winner = null;
            if (winner != null && winner.Wins < int.MaxValue) winner.Wins++;
            Snapshot();
            return true;
        }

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
            ranked.Sort((a, b) => { int wins = b.Wins.CompareTo(a.Wins); return wins != 0 ? wins : a.Id.CompareTo(b.Id); });
            var rows = new List<ScoreEntry>(Math.Min(ranked.Count, MaxPublicRows));
            // Keep wire/UI growth bounded; internal identities retain every score for this room lifetime.
            foreach (var entry in ranked)
            {
                if (rows.Count == MaxPublicRows) break;
                rows.Add(new ScoreEntry(entry.Id, entry.Name, entry.Emoji, entry.Wins, entry.Human));
            }
            snapshot = rows.AsReadOnly();
        }
    }
}
