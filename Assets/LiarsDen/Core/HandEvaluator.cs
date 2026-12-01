using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    public enum HandCategory
    {
        HighCard = 0,
        Pair = 1,
        TwoPair = 2,
        ThreeOfAKind = 3,
        Straight = 4,
        Flush = 5,
        FullHouse = 6,
        FourOfAKind = 7,
        StraightFlush = 8,
    }

    /// <summary>
    /// A poker hand's strength. engine.js returns an array <c>[category, ...tiebreaks]</c> compared
    /// lexicographically with missing entries as 0 (<c>cmpS</c>). This packs the same array into one int
    /// (category in bits 20+, then up to five 4-bit tiebreak ranks), so plain integer comparison gives
    /// exactly the same ordering.
    /// </summary>
    [Serializable]
    public readonly struct HandScore : IComparable<HandScore>, IEquatable<HandScore>
    {
        public readonly int Value;

        public HandScore(int value)
        {
            Value = value;
        }

        public HandCategory Category => (HandCategory)(Value >> 20);

        /// <summary>Tiebreak i (0-based), i.e. engine.js <c>score[i + 1]</c>; 0 when absent.</summary>
        public int this[int i] => i < 0 || i > 4 ? 0 : (Value >> (16 - 4 * i)) & 0xF;

        internal static HandScore Make(int category, int t0 = 0, int t1 = 0, int t2 = 0, int t3 = 0, int t4 = 0)
            => new HandScore(Encode(category, t0, t1, t2, t3, t4));

        internal static int Encode(int category, int t0 = 0, int t1 = 0, int t2 = 0, int t3 = 0, int t4 = 0)
            => (category << 20) | (t0 << 16) | (t1 << 12) | (t2 << 8) | (t3 << 4) | t4;

        public int CompareTo(HandScore other) => Value.CompareTo(other.Value);
        public bool Equals(HandScore other) => Value == other.Value;
        public override bool Equals(object obj) => obj is HandScore other && Equals(other);
        public override int GetHashCode() => Value;
        public static bool operator ==(HandScore a, HandScore b) => a.Value == b.Value;
        public static bool operator !=(HandScore a, HandScore b) => a.Value != b.Value;
        public static bool operator >(HandScore a, HandScore b) => a.Value > b.Value;
        public static bool operator <(HandScore a, HandScore b) => a.Value < b.Value;
        public static bool operator >=(HandScore a, HandScore b) => a.Value >= b.Value;
        public static bool operator <=(HandScore a, HandScore b) => a.Value <= b.Value;

        public override string ToString() => $"[{(int)Category},{this[0]},{this[1]},{this[2]},{this[3]},{this[4]}] {HandEvaluator.HandName(this)}";
    }

    /// <summary>Poker hand evaluation (engine.js <c>evalAny</c>, <c>bestHand</c>, <c>handName</c>).</summary>
    public static class HandEvaluator
    {
        /// <summary>
        /// Faithful port of engine.js <c>evalAny</c>: scores up to 5 cards as they are.
        /// Straights and flushes only count with exactly 5 cards. Ace is low in A-2-3-4-5.
        /// </summary>
        public static HandScore EvalAny(IReadOnlyList<Card> cs)
        {
            int n = cs.Count;
            if (n == 0) return default;

            var rs = new int[n];
            for (int i = 0; i < n; i++) rs[i] = cs[i].Rank;
            Array.Sort(rs);
            Array.Reverse(rs); // high to low

            var counts = new Dictionary<int, int>();
            foreach (int r in rs) counts[r] = counts.TryGetValue(r, out int c) ? c + 1 : 1;
            // Groups sorted by count desc, then rank desc: [count, rank].
            var g = new List<(int count, int rank)>();
            foreach (var kv in counts) g.Add((kv.Value, kv.Key));
            g.Sort((x, y) => x.count != y.count ? y.count - x.count : y.rank - x.rank);

            int sh = 0;
            bool fl = false;
            if (n == 5)
            {
                fl = true;
                for (int i = 1; i < 5; i++) if (cs[i].Suit != cs[0].Suit) fl = false;
                if (g.Count == 5)
                {
                    if (rs[0] - rs[4] == 4) sh = rs[0];
                    else if (rs[0] == 14 && rs[1] == 5) sh = 5;
                }
            }

            if (sh != 0 && fl) return HandScore.Make(8, sh);
            if (g[0].count == 4) return Make(7, Prepend(g[0].rank, Kick(g, 1)));
            if (g[0].count == 3 && g.Count > 1 && g[1].count >= 2) return HandScore.Make(6, g[0].rank, g[1].rank);
            if (fl) return Make(5, rs);
            if (sh != 0) return HandScore.Make(4, sh);
            if (g[0].count == 3) return Make(3, Prepend(g[0].rank, Kick(g, 1)));
            if (g[0].count == 2 && g.Count > 1 && g[1].count == 2) return Make(2, Prepend(g[0].rank, Prepend(g[1].rank, Kick(g, 2))));
            if (g[0].count == 2) return Make(1, Prepend(g[0].rank, Kick(g, 1)));
            return Make(0, rs);
        }

        /// <summary>
        /// Best poker hand from any number of cards (engine.js <c>bestHand</c>): up to 5 cards are scored as-is,
        /// 6 or 7 cards get the best 5-card hand. Uses a direct evaluator for 6+ cards because bots call this
        /// thousands of times per decision; tests check it against <see cref="BestHandExhaustive"/>.
        /// </summary>
        public static HandScore BestHand(IReadOnlyList<Card> cards)
        {
            int n = cards.Count;
            if (n == 0) return default;
            if (n <= 5) return EvalAny(cards);
            var arr = new Card[n];
            for (int i = 0; i < n; i++) arr[i] = cards[i];
            return new HandScore(ScoreBest(arr, n));
        }

        /// <summary>
        /// Line-for-line port of engine.js <c>bestHand</c>: tries every 5-card subset with <see cref="EvalAny"/>.
        /// Slow; kept as the reference the fast path is tested against.
        /// </summary>
        public static HandScore BestHandExhaustive(IReadOnlyList<Card> cards)
        {
            int n = cards.Count;
            if (n == 0) return default;
            if (n <= 5) return EvalAny(cards);
            HandScore best = default;
            bool any = false;
            var sub = new List<Card>(n);
            if (n == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    sub.Clear();
                    for (int k = 0; k < n; k++) if (k != i) sub.Add(cards[k]);
                    var s = EvalAny(sub);
                    if (!any || s > best) { best = s; any = true; }
                }
                return best;
            }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    sub.Clear();
                    for (int k = 0; k < n; k++) if (k != i && k != j) sub.Add(cards[k]);
                    var s = EvalAny(sub);
                    if (!any || s > best) { best = s; any = true; }
                }
            return best;
        }

        /// <summary>Human-readable hand name, e.g. "a pair of Kings", "Kings full of 2s" (engine.js <c>handName</c>).</summary>
        public static string HandName(HandScore s)
        {
            int a = s[0], b = s[1];
            switch (s.Category)
            {
                case HandCategory.Pair: return $"a pair of {Names.RankPlural(a)}";
                case HandCategory.TwoPair: return $"{Names.RankPlural(a)} and {Names.RankPlural(b)}";
                case HandCategory.ThreeOfAKind: return $"three {Names.RankPlural(a)}";
                case HandCategory.Straight: return $"a straight to the {Names.RankName(a)}";
                case HandCategory.Flush: return "a flush";
                case HandCategory.FullHouse: return $"{Names.RankPlural(a)} full of {Names.RankPlural(b)}";
                case HandCategory.FourOfAKind: return $"four {Names.RankPlural(a)}";
                case HandCategory.StraightFlush: return "a straight flush";
                default: return $"{Names.RankName(a)} high";
            }
        }

        // ---------- fast best-of-N evaluator (no allocations; same ordering as the exhaustive search) ----------

        /// <summary>Best 5-card score from cards[0..n). Standard Hold'em evaluation, Ace low in the wheel.</summary>
        internal static int ScoreBest(Card[] c, int n)
        {
            Span<int> rankCount = stackalloc int[15];
            Span<int> suitCount = stackalloc int[4];
            Span<int> suitMask = stackalloc int[4];
            int mask = 0;
            for (int i = 0; i < n; i++)
            {
                int r = c[i].Rank, s = c[i].Suit;
                rankCount[r]++;
                suitCount[s]++;
                suitMask[s] |= 1 << r;
                mask |= 1 << r;
            }

            int flushSuit = -1;
            for (int s = 0; s < 4; s++) if (suitCount[s] >= 5) flushSuit = s;
            if (flushSuit >= 0)
            {
                int sf = StraightHigh(suitMask[flushSuit]);
                if (sf > 0) return HandScore.Encode(8, sf);
            }

            int quad = 0, t1 = 0, t2 = 0, p1 = 0, p2 = 0;
            for (int r = 14; r >= 2; r--)
            {
                int k = rankCount[r];
                if (k >= 4) { if (quad == 0) quad = r; }
                else if (k == 3) { if (t1 == 0) t1 = r; else if (t2 == 0) t2 = r; }
                else if (k == 2) { if (p1 == 0) p1 = r; else if (p2 == 0) p2 = r; }
            }

            // Layout: category << 20 | t0 << 16 | t1 << 12 | t2 << 8 | t3 << 4 | t4 (see HandScore).
            if (quad != 0) return (7 << 20) | (quad << 16) | (PackTop(mask, 1, quad, 0) << 12);
            if (t1 != 0 && (t2 != 0 || p1 != 0)) return HandScore.Encode(6, t1, Math.Max(t2, p1));
            if (flushSuit >= 0) return (5 << 20) | PackTop(suitMask[flushSuit], 5, 0, 0);
            int st = StraightHigh(mask);
            if (st > 0) return HandScore.Encode(4, st);
            if (t1 != 0) return (3 << 20) | (t1 << 16) | (PackTop(mask, 2, t1, 0) << 8);
            if (p2 != 0) return (2 << 20) | (p1 << 16) | (p2 << 12) | (PackTop(mask, 1, p1, p2) << 8);
            if (p1 != 0) return (1 << 20) | (p1 << 16) | (PackTop(mask, 3, p1, 0) << 4);
            return PackTop(mask, 5, 0, 0);
        }

        /// <summary>High card of the best straight in a rank bitmask (bit r = rank r present), 5 for the wheel, else 0.</summary>
        static int StraightHigh(int m)
        {
            if ((m & (1 << 14)) != 0) m |= 1 << 1; // Ace also plays low
            for (int high = 14; high >= 5; high--)
            {
                int need = 0x1F << (high - 4);
                if ((m & need) == need) return high;
            }
            return 0;
        }

        /// <summary>
        /// The <paramref name="count"/> highest ranks present in the bitmask (skipping two excluded ranks),
        /// packed high-to-low into 4-bit nibbles and zero-filled, e.g. count 3 → r1 &lt;&lt; 8 | r2 &lt;&lt; 4 | r3.
        /// </summary>
        static int PackTop(int m, int count, int ex1, int ex2)
        {
            int packed = 0, got = 0;
            for (int r = 14; r >= 2 && got < count; r--)
            {
                if ((m & (1 << r)) == 0 || r == ex1 || r == ex2) continue;
                packed = (packed << 4) | r;
                got++;
            }
            return packed << (4 * (count - got));
        }

        // ---------- helpers for the faithful port ----------

        static List<int> Kick(List<(int count, int rank)> g, int from)
        {
            var k = new List<int>();
            for (int i = from; i < g.Count; i++) k.Add(g[i].rank);
            return k;
        }

        static List<int> Prepend(int first, List<int> rest)
        {
            rest.Insert(0, first);
            return rest;
        }

        static HandScore Make(int category, IReadOnlyList<int> t)
        {
            int Get(int i) => i < t.Count ? t[i] : 0;
            return HandScore.Make(category, Get(0), Get(1), Get(2), Get(3), Get(4));
        }
    }
}
