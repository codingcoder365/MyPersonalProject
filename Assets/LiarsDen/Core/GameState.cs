using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    public enum GameMode { Deck, Poker }

    /// <summary>
    /// engine.js <c>phase</c>. <see cref="Turn"/> means <see cref="Game.Turn"/> may act (a bot in Turn is "thinking":
    /// its action is a scheduled wait). <see cref="Busy"/> means a scheduled step (deal, reveal, revolver) is pending.
    /// </summary>
    public enum Phase { Busy, Turn, Over }

    public enum ActionType { Play, Liar, Call, Fold, Coward, AllIn, Match, Switch, Accept }

    /// <summary>Sound / effect cue names (engine.js <c>fx(G, name)</c>). Lower-cased they match the JS strings.</summary>
    public enum FxKind { Deal, Card, Call, Bid, Lie, Truth, Spin, Bang, Click, End }

    public enum SceneKind { DeckReveal, Showdown, Pull }

    public enum PullStage { Spin, Result }

    /// <summary>What a scheduled wait does when it fires (engine.js <c>wait.k</c>).</summary>
    public enum WaitKind { Round, Bot, Turn, DeckReveal, Pulls, PullResult, PullDone, PokerNext }

    /// <summary>A human taking a seat (engine.js <c>{name, emoji, key}</c>). Key is the network identity.</summary>
    [Serializable]
    public sealed class HumanSeat
    {
        public string Name;
        public string Emoji;
        public string Key;

        public HumanSeat() { }

        public HumanSeat(string name, string emoji, string key)
        {
            Name = name;
            Emoji = emoji;
            Key = key;
        }
    }

    /// <summary>
    /// A player action (engine.js <c>{type, idx}</c>). Deck: Play (1–3 or 1–5 indices), Liar, Accept (First Out final claim only).
    /// Poker: Call, Fold, Coward, AllIn, Match, Switch (Index = 0 or 1; in JS this is <c>idx</c> as a number).
    /// </summary>
    [Serializable]
    public sealed class GameAction
    {
        public ActionType Type;
        public int[] Indices;
        public int Index;

        public static GameAction Play(params int[] indices) => new GameAction { Type = ActionType.Play, Indices = indices };
        public static GameAction Accept() => new GameAction { Type = ActionType.Accept };
        public static GameAction Liar() => new GameAction { Type = ActionType.Liar };
        public static GameAction Call() => new GameAction { Type = ActionType.Call };
        public static GameAction Fold() => new GameAction { Type = ActionType.Fold };
        public static GameAction Coward() => new GameAction { Type = ActionType.Coward };
        public static GameAction AllIn() => new GameAction { Type = ActionType.AllIn };
        public static GameAction Match() => new GameAction { Type = ActionType.Match };
        public static GameAction Switch(int index) => new GameAction { Type = ActionType.Switch, Index = index };

        public override string ToString() => Type == ActionType.Play
            ? $"Play[{(Indices == null ? "null" : string.Join(",", Indices))}]"
            : Type == ActionType.Switch ? $"Switch[{Index}]" : Type.ToString();
    }

    /// <summary>Each player's personal revolver. Deck: 6 chambers, Bullet is the loaded chamber, Shots survived so far.</summary>
    public sealed class Gun
    {
        /// <summary>SECRET. Never put this in a view.</summary>
        public int Bullet;
        public int Shots;
    }

    public sealed class Player
    {
        /// <summary>False for an unused fixed slot in a humans-only table; not an eliminated player.</summary>
        public bool Participating = true;
        public int Pid;
        public string Name;
        public string Emoji;
        public bool Human;
        public string Key;
        public double Bluff;
        public double Suspicion;
        public VoiceLines Lines;
        public bool Alive = true;
        public Gun Gun = new Gun();
        /// <summary>PRIVATE to this player except inside a reveal or showdown scene.</summary>
        public List<Card> Hand = new List<Card>();
        /// <summary>Deck mode: truthful cards this player has played this round (used by bots).</summary>
        public int TruthPlayed;
        public bool CowardUsed;
        /// <summary>
        /// HOST-ONLY match statistics for room standings and awards. Never copied into a <see cref="GameView"/>:
        /// LiesTold counts plays that contained a lie, including uncalled ones, so it is only published by the
        /// room ledger after the match is over. They never affect rules, bots or randomness.
        /// </summary>
        public int LiesTold, LiesCaught, GoodCalls, BadCalls, ShotsSurvived, AllIns;
        /// <summary>The <see cref="Game.RoundNumber"/> in which this player was eliminated; 0 while still in.</summary>
        public int OutRound;
    }

    public sealed class LastPlay
    {
        public int Pid;
        public List<Card> Cards;
    }

    /// <summary>Liar's Deck round state (engine.js <c>G.deck</c>).</summary>
    public sealed class DeckState
    {
        public int RoundWinner = -1;
        public DeckComposition Composition = new DeckComposition();
        public Card Table;
        public LastPlay Last;
        public int Pile;
        /// <summary>Cards each seat has claimed this round.</summary>
        public int[] Claims = new int[4];
    }

    /// <summary>Liar's Poker hand state (engine.js <c>G.ph</c>).</summary>
    public sealed class PokerState
    {
        /// <summary>SECRET: the undealt deck (switches draw from the end).</summary>
        public List<Card> Deck;
        /// <summary>All 5 community cards, dealt face down; only the first <see cref="Shown"/> are public.</summary>
        public List<Card> Board;
        public int Shown;
        /// <summary>0 = pre-flop, 1 = flop, 2 = turn, 3 = river.</summary>
        public int Stage;
        public int[] Bets = new int[4];
        public bool[] Folded = { true, true, true, true };
        public bool[] Coward = new bool[4];
        public bool[] Switched = new bool[4];
        /// <summary>Seat that went all in, or -1.</summary>
        public int AllIn = -1;
        public int Starter;
        /// <summary>Seats still to act this betting round, in order. Queue[0] is the seat whose turn it is.</summary>
        public List<int> Queue = new List<int>();
    }

    public sealed class ScheduledWait
    {
        public long At;
        public WaitKind Kind;
        /// <summary>Only for <see cref="WaitKind.Round"/> at game start.</summary>
        public int Starter;
    }

    /// <summary>One queued revolver pull.</summary>
    public sealed class Pull
    {
        public int Pid;
        /// <summary>Poker only: bullets loaded (the player's bet).</summary>
        public int Bullets;
        public string Why;
    }

    /// <summary>Where the next round starts once all pulls are done (engine.js <c>G.after</c>).</summary>
    public sealed class AfterPulls
    {
        public GameMode Kind;
        public int From;
    }

    [Serializable]
    public sealed class ShowdownRow
    {
        public int Pid;
        public List<Card> Hand;
        public string Name;
        public bool Win;

        public ShowdownRow Clone() => new ShowdownRow { Pid = Pid, Hand = new List<Card>(Hand), Name = Name, Win = Win };
    }

    /// <summary>
    /// A full-screen moment (engine.js <c>G.scene</c>). Which fields are set depends on <see cref="Kind"/>:
    /// <list type="bullet">
    /// <item>DeckReveal: Accused, Caller, Cards (the accused's last play, now public), Truth (per card), Table, Lied.</item>
    /// <item>Showdown: Board, Rows (hands of everyone still in, now public), Winners.</item>
    /// <item>Pull: Pid, Why, Odds, Stage. Dead / Jam / Line are only meaningful once Stage is Result.</item>
    /// </list>
    /// Clients use <see cref="Id"/> to play each scene once.
    /// </summary>
    [Serializable]
    public sealed class Scene
    {
        public int Id;
        public SceneKind Kind;

        // Pull
        public int Pid = -1;
        public string Why;
        public string Odds;
        public PullStage Stage;
        public bool Dead;
        public bool Jam;
        public string Line;

        // DeckReveal
        public int Accused = -1;
        public int Caller = -1;
        public List<Card> Cards;
        public List<bool> Truth;
        public Card Table;
        public bool Lied;

        // Showdown
        public List<Card> Board;
        public List<ShowdownRow> Rows;
        public List<int> Winners;

        public Scene Clone()
        {
            var s = (Scene)MemberwiseClone();
            if (Cards != null) s.Cards = new List<Card>(Cards);
            if (Truth != null) s.Truth = new List<bool>(Truth);
            if (Board != null) s.Board = new List<Card>(Board);
            if (Winners != null) s.Winners = new List<int>(Winners);
            if (Rows != null) s.Rows = Rows.ConvertAll(r => r.Clone());
            return s;
        }
    }

    /// <summary>A speech bubble. N increases every time anyone speaks so each client shows it once.</summary>
    [Serializable]
    public sealed class Bubble
    {
        public string Text;
        public int N;
    }

    /// <summary>The latest effect cue. N increases with each cue so each client plays it once.</summary>
    [Serializable]
    public sealed class FxEvent
    {
        public FxKind Kind;
        public int N;
    }

    [Serializable]
    public sealed class GameResult
    {
        /// <summary>Winning seat, or -1 when The House wins.</summary>
        public int Winner;
        public string Name;
        public string Emoji;
    }

    /// <summary>
    /// The whole authoritative game state (engine.js <c>G</c>). Only the host holds this. It contains every
    /// hand and the revolver secrets, so never send it anywhere: send <see cref="GameEngine.View"/> instead.
    /// </summary>
    public sealed class Game
    {
        public GameMode Mode;
        public DeckRule DeckRule;
        public int MaxPlayCards = 3;
        /// <summary>Bumped on every change (engine.js <c>v</c>). Clients can skip re-rendering when unchanged.</summary>
        public int Version = 1;
        public Player[] Players;
        public int Turn;
        public Phase Phase = Phase.Busy;
        public ScheduledWait Wait;
        public Scene Scene;
        public int SceneId;
        /// <summary>Rounds (Deck) or hands (Poker) dealt so far; eliminations in the same round tie for placement.</summary>
        public int RoundNumber;
        public string Message = "Shuffling…";
        public Bubble[] Bubbles = new Bubble[4];
        public int BubbleCounter;
        public FxEvent Fx;
        public int FxCounter;
        public string House;
        public bool Over;
        public GameResult Result;
        public DeckState Deck;
        public PokerState Poker;
        public List<Pull> Pulls = new List<Pull>();
        public AfterPulls After;
        /// <summary>SECRET: the outcome of the pull in progress, decided at spin time and revealed at result time.</summary>
        public bool PullDead;
        public bool PullFull;
        /// <summary>Deck mode: the seat that last called liar.</summary>
        public int Caller = -1;
        public long Now;
        public Random Rng;

        /// <summary>
        /// Diagnostics (not in engine.js): how many times a bot chose an illegal action and the engine had to
        /// fall back to a safe one. Should stay 0; the simulation tests assert it.
        /// </summary>
        public int BotFallbacks;
    }
}
