using System.Collections.Generic;

namespace LiarsDen.Core
{
    /// <summary>Speech-bubble lines for one character (engine.js <c>lines</c>).</summary>
    public sealed class VoiceLines
    {
        public readonly string[] Play;
        public readonly string[] Call;
        public readonly string[] Caught;
        public readonly string[] Survive;

        public VoiceLines(string[] play, string[] call, string[] caught, string[] survive)
        {
            Play = play;
            Call = call;
            Caught = caught;
            Survive = survive;
        }
    }

    /// <summary>A bot personality (engine.js <c>E.BOTS</c>). Higher Bluff lies and gambles more; higher Suspicion calls more.</summary>
    public sealed class BotProfile
    {
        public readonly string Name;
        public readonly string Emoji;
        public readonly double Bluff;
        public readonly double Suspicion;
        public readonly VoiceLines Lines;

        public BotProfile(string name, string emoji, double bluff, double suspicion, VoiceLines lines)
        {
            Name = name;
            Emoji = emoji;
            Bluff = bluff;
            Suspicion = suspicion;
            Lines = lines;
        }
    }

    /// <summary>All the game's text content, ported verbatim from engine.js.</summary>
    public static class Content
    {
        public static readonly BotProfile[] Bots =
        {
            new BotProfile("Lucky Lou", "🐀", 0.5, 0.04, new VoiceLines(
                new[] { "Easy money.", "Trust me, pal.", "Read ’em and weep.", "Honest as the day is long." },
                new[] { "LIAR! I can smell it.", "Nah. Nah nah nah. Liar.", "You’re sweatin’, pal." },
                new[] { "…okay, bad lie.", "Hey, worth a shot!", "I was testin’ ya." },
                new[] { "HA! Still breathin’!", "Lucky Lou, baby!", "Can’t kill a rat." })),
            new BotProfile("Madame Vex", "🐍", 0.25, 0.12, new VoiceLines(
                new[] { "Mmm. Obviously.", "As foretold.", "The cards told me so." },
                new[] { "Darling, you’re lying.", "How tragic. Liar.", "I can see your soul, and it’s lying." },
                new[] { "A tiny fib. Hardly a crime.", "Ugh. Fine." },
                new[] { "The spirits favor me.", "Not today, sweetie." })),
            new BotProfile("Big Tony", "🐷", 0.65, -0.04, new VoiceLines(
                new[] { "Yeah. That’s what I got.", "Don’t look at me like that.", "Tony don’t lie." },
                new[] { "You’re lyin’ to Tony?!", "LIAR! I’m insulted.", "Show me. Now." },
                new[] { "Ey, it was a joke!", "Tony don’t wanna talk about it." },
                new[] { "Tony don’t go down like that.", "Ha! Bulletproof." })),
        };

        public static readonly VoiceLines HumanLines = new VoiceLines(
            new[] { "Trust me." },
            new[] { "LIAR!" },
            new[] { "…okay, fair." },
            new[] { "Phew.", "Still here, baby.", "Not today." });

        /// <summary>
        /// The six playable regulars: Rook, Velvet, Pockets, Professor Plumage, Eight-Ball, Rudy (a deliberately small cast,
        /// 2026-12-01). Protocol falls back to the first entry for anything else, including retired avatars.
        /// </summary>
        public static readonly string[] Avatars = { "🦝", "🦊", "🐸", "🦉", "🐙", "🐔" };

        public static readonly string[] HouseLines =
        {
            "Place your lies, sinners.", "The House always collects.", "Nobody leaves this table clean.",
            "Lie well, or lie down.", "Every chamber has a story.", "I love a good liar. I love a bad one more.",
        };

        public static readonly string[] DeathLines =
        {
            "…and that’s a wrap.", "Should’ve told the truth.", "See you downstairs.", "The House collects.", "Another soul for the jar.",
        };

        /// <summary>Poker stage names, indexed by stage 0..3.</summary>
        public static readonly string[] Stages = { "Pre-flop", "The flop", "The turn", "The river" };

        /// <summary>How many community cards are face up at each poker stage (engine.js <c>SHOWN</c>).</summary>
        public static readonly int[] ShownByStage = { 0, 3, 4, 5 };

        // Poker bot chatter (inline arrays in engine.js).
        internal static readonly string[] PokerCallLines = { "Call.", "I’m in.", "Load it.", "Another one." };
        internal static readonly string[] PokerFoldLines = { "I’m out.", "Fold. Don’t look at me.", "Nope." };
        internal static readonly string[] PokerMatchLines = { "Fine. Match.", "You don’t scare me.", "Let’s dance." };
        internal static readonly string[] PokerWinLines = { "Easy.", "The House loves me.", "Read ’em and weep." };
    }

    /// <summary>Card and hand naming helpers (engine.js <c>DK</c>, <c>D1</c>, <c>ICON</c>, <c>rl</c>, <c>one</c>, <c>many</c>).</summary>
    public static class Names
    {
        static readonly Dictionary<int, string> RankLetters = new Dictionary<int, string> { { 11, "J" }, { 12, "Q" }, { 13, "K" }, { 14, "A" } };
        static readonly Dictionary<int, string> RankWords = new Dictionary<int, string> { { 11, "Jack" }, { 12, "Queen" }, { 13, "King" }, { 14, "Ace" } };

        /// <summary>Card label: "2".."10", "J", "Q", "K", "A" (engine.js <c>E.rl</c>).</summary>
        public static string RankLabel(int rank) => RankLetters.TryGetValue(rank, out var s) ? s : rank.ToString();

        /// <summary>Singular rank name: "7", "Jack", "Ace" (engine.js <c>one</c>).</summary>
        public static string RankName(int rank) => RankWords.TryGetValue(rank, out var s) ? s : rank.ToString();

        /// <summary>Plural rank name: "7s", "Jacks", "Aces" (engine.js <c>many</c>).</summary>
        public static string RankPlural(int rank) => rank <= 10 ? rank + "s" : RankName(rank) + "s";

        /// <summary>"Kings" / "Queens" / "Aces" for a Liar's Deck table card (engine.js <c>E.DK</c>).</summary>
        public static string DeckPlural(Card table) => DeckSingular(table) + "s";

        /// <summary>"King" / "Queen" / "Ace" for a Liar's Deck table card (engine.js <c>E.D1</c>).</summary>
        public static string DeckSingular(Card table) => table.IsJoker ? "Joker" : RankName(table.Rank);

        /// <summary>Liar's Deck card icon (engine.js <c>E.ICON</c>).</summary>
        public static string DeckIcon(Card c)
        {
            if (c.IsJoker) return "😈";
            switch (c.Rank)
            {
                case 13: return "👑";
                case 12: return "💋";
                case 14: return "♠️";
                default: return "?";
            }
        }
    }

    /// <summary>Engine timings in milliseconds (engine.js <c>T</c>).</summary>
    public static class Timing
    {
        public const int ThinkMin = 900;
        public const int ThinkMax = 1800;
        public const int Act = 650;
        public const int Call = 1100;
        public const int Reveal = 2800;
        public const int Showdown = 3800;
        public const int Spin = 1700;
        public const int SpinJitter = 600;
        public const int Result = 2100;
        public const int Round = 1000;
        public const int Stage = 1100;
        public const int AllFold = 1400;
        public const int Gap = 450;
        /// <summary>Delay before a freshly botified seat acts (inline 800 in engine.js botify).</summary>
        public const int BotifyDelay = 800;
    }

    /// <summary>Error strings returned by <see cref="GameEngine.Act"/>, verbatim from engine.js.</summary>
    public static class Errors
    {
        public const string GameOver = "The game is over.";
        public const string NotInHand = "You’re not in this hand.";
        public const string NotYourTurn = "Not your turn.";
        public const string BadAction = "Bad action.";
        public const string OutOfCards = "You’re out of cards. You have to call it.";
        public const string PlayOneToThree = "Play 1 to 3 cards.";
        public const string NothingToCall = "There’s nothing to call yet.";
        public const string AlreadyFolded = "You already folded.";
        public const string CantSwitch = "You can’t switch right now.";
        public const string AllInMatchOrFold = "Someone’s all in. Match or fold.";
        public const string CowardUsed = "You already used your coward’s fold.";
    }
}
