using System;

namespace LiarsDen.Core
{
    public enum DeckRule { Standard, Shifty }

    /// <summary>The public ORIGINAL full-deck mix for a round, never the hidden undealt remainder.</summary>
    [Serializable]
    public sealed class DeckComposition
    {
        public int Kings { get; }
        public int Queens { get; }
        public int Aces { get; }
        public int Jokers { get; }
        public int Total => Kings + Queens + Aces + Jokers;
        public bool IsStandard => Kings == 6 && Queens == 6 && Aces == 6 && Jokers == 2;

        public DeckComposition(int kings = 6, int queens = 6, int aces = 6, int jokers = 2)
        { Kings = kings; Queens = queens; Aces = aces; Jokers = jokers; }

        public int Count(Card rank) => rank == Card.King ? Kings : rank == Card.Queen ? Queens : rank == Card.Ace ? Aces : rank.IsJoker ? Jokers : 0;
        public DeckComposition Copy() => new DeckComposition(Kings, Queens, Aces, Jokers);

        internal static DeckComposition ForRound(DeckRule rule, Random rng)
        {
            // Crucially, Standard consumes no extra RNG calls: the existing seeded game is unchanged.
            if (rule == DeckRule.Standard) return new DeckComposition();
            int[] counts = { 4, 6, 8 };
            for (int i = counts.Length - 1; i > 0; i--) {
                int j = rng.Next(i + 1), swap = counts[i]; counts[i] = counts[j]; counts[j] = swap;
            }
            return new DeckComposition(counts[0], counts[1], counts[2], 2);
        }
    }
}
