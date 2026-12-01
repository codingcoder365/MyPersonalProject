using System;

namespace LiarsDen.Core
{
    /// <summary>
    /// One card. Both modes share this type so a hand is always a <c>List&lt;Card&gt;</c>.
    /// <list type="bullet">
    /// <item>Liar's Poker: a standard 52-card deck. <see cref="Rank"/> 2..14 (11 = J, 12 = Q, 13 = K, 14 = A),
    /// <see cref="Suit"/> 0..3 = ♣ ♦ ♥ ♠ (engine.js <c>{r, s}</c>).</item>
    /// <item>Liar's Deck: <see cref="King"/>, <see cref="Queen"/>, <see cref="Ace"/> and the wild <see cref="Joker"/>,
    /// all with <see cref="Suit"/> = <see cref="NoSuit"/> (engine.js strings 'K', 'Q', 'A', 'J').</item>
    /// </list>
    /// </summary>
    [Serializable]
    public readonly struct Card : IEquatable<Card>
    {
        public const int NoSuit = -1;
        public const int JokerRank = 0;

        public static readonly string[] SuitSymbols = { "♣", "♦", "♥", "♠" };

        public static readonly Card King = new Card(13, NoSuit);
        public static readonly Card Queen = new Card(12, NoSuit);
        public static readonly Card Ace = new Card(14, NoSuit);
        public static readonly Card Joker = new Card(JokerRank, NoSuit);

        /// <summary>The three possible Liar's Deck table cards, in engine.js order ['K','Q','A'].</summary>
        public static readonly Card[] DeckTableCards = { King, Queen, Ace };

        public readonly int Rank;
        public readonly int Suit;

        public Card(int rank, int suit)
        {
            Rank = rank;
            Suit = suit;
        }

        /// <summary>True for Liar's Deck cards (no suit).</summary>
        public bool IsDeckCard => Suit == NoSuit;

        public bool IsJoker => Suit == NoSuit && Rank == JokerRank;

        /// <summary>
        /// Short code. Liar's Deck: "K", "Q", "A", "J" (Joker), as in engine.js.
        /// Poker: rank label then suit symbol, e.g. "10♠", "Q♥".
        /// </summary>
        public string Code => IsDeckCard
            ? (IsJoker ? "J" : Names.RankLabel(Rank))
            : Names.RankLabel(Rank) + (Suit >= 0 && Suit < SuitSymbols.Length ? SuitSymbols[Suit] : "?");

        public bool Equals(Card other) => Rank == other.Rank && Suit == other.Suit;
        public override bool Equals(object obj) => obj is Card other && Equals(other);
        public override int GetHashCode() => Rank * 8 + (Suit + 1);
        public static bool operator ==(Card a, Card b) => a.Equals(b);
        public static bool operator !=(Card a, Card b) => !a.Equals(b);
        public override string ToString() => Code;
    }
}
