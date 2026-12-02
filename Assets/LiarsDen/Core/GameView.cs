using System;
using System.Collections.Generic;

namespace LiarsDen.Core
{
    /// <summary>
    /// What one seat is allowed to see (engine.js <c>E.view</c>). A snapshot: later changes to the game don't touch it.
    /// Contains no other player's hand, no revolver chamber, no undealt cards, and no face-down board cards.
    /// The only exceptions are the public moments inside <see cref="Scene"/> (a deck reveal shows the accused's
    /// played cards; a showdown shows the hands still in).
    /// </summary>
    [Serializable]
    public sealed class GameView
    {
        public GameMode Mode;
        public int Version;
        public int Turn;
        public Phase Phase;
        public string Message;
        public string House;
        /// <summary>Latest bubble per seat (null if that seat hasn't spoken).</summary>
        public Bubble[] Bubbles;
        public FxEvent Fx;
        public bool Over;
        public GameResult Result;
        /// <summary>The seat this view is for, or -1 for a spectator / TV.</summary>
        public int Me;
        public Scene Scene;
        public PlayerView[] Players;
        /// <summary>Deck mode only (null until the first deal).</summary>
        public DeckView Deck;
        /// <summary>Poker mode only (null until the first deal).</summary>
        public PokerView Poker;

        // Only for a seated viewer (Me >= 0). Null / false for spectators.
        public List<Card> Hand;
        public bool CowardUsed;
        public bool Switched;
        public bool MyTurn;
    }

    /// <summary>Public info about one seat. Note: a card COUNT, never the cards.</summary>
    [Serializable]
    public sealed class PlayerView
    {
        public bool Participating = true;
        public int Pid;
        public string Name;
        public string Emoji;
        public bool Human;
        public bool Alive;
        public int Cards;
        /// <summary>Deck revolver pulls survived (chambers left = 6 - Shots).</summary>
        public int Shots;

        // Poker only (default values in deck mode).
        public int Bet;
        public bool Folded;
        public bool Coward;
        public bool AllIn;
    }

    [Serializable]
    public sealed class DeckView
    {
        public int MaxPlayCards = 3;
        /// <summary>Public emptied-hand claimant awaiting Liar or Accept; -1 otherwise.</summary>
        public int FinalClaim = -1;
        /// <summary>Confirmed public First Out winner for the current round, or -1 before acceptance/reveal.</summary>
        public int RoundWinner = -1;
        public DeckComposition Composition = new DeckComposition();
        public Card Table;
        public int Pile;
        /// <summary>The last play: who, and how many cards (never which cards). Null at the start of a round.</summary>
        public LastPlayView Last;
    }

    [Serializable]
    public sealed class LastPlayView
    {
        public int Pid;
        public int N;
    }

    [Serializable]
    public sealed class PokerView
    {
        public int Stage;
        /// <summary>Face-up community cards only.</summary>
        public List<Card> Board;
        public int AllIn;
        /// <summary>Total bullets bet by everyone.</summary>
        public int Pot;
    }

    public static partial class GameEngine
    {
        /// <summary>
        /// Build the view for <paramref name="pid"/> (0..3), or -1 for a spectator / TV that sees no hand.
        /// Send each seat only its own view.
        /// </summary>
        public static GameView View(Game g, int pid)
        {
            var me = pid >= 0 && pid < g.Players.Length && g.Players[pid].Participating ? g.Players[pid] : null;
            var ph = g.Poker;
            bool poker = g.Mode == GameMode.Poker && ph != null;

            var v = new GameView
            {
                Mode = g.Mode,
                Version = g.Version,
                Turn = g.Turn,
                Phase = g.Phase,
                Message = g.Message,
                House = g.House,
                Bubbles = (Bubble[])g.Bubbles.Clone(),
                Fx = g.Fx,
                Over = g.Over,
                Result = g.Result,
                Me = me != null ? pid : -1,
                Scene = g.Scene?.Clone(),
                Players = new PlayerView[g.Players.Length],
            };
            for (int i = 0; i < g.Players.Length; i++)
            {
                var p = g.Players[i];
                var o = new PlayerView
                {
                    Pid = p.Pid, Participating = p.Participating, Name = p.Name, Emoji = p.Emoji, Human = p.Human, Alive = p.Alive,
                    Cards = p.Hand.Count, Shots = p.Gun.Shots,
                };
                // Poker's internal Folded=true also excludes unused slots from turn queues.
                // An empty public seat is not a player who folded: retain neutral defaults.
                if (poker && p.Participating)
                {
                    o.Bet = ph.Bets[p.Pid];
                    o.Folded = ph.Folded[p.Pid];
                    o.Coward = ph.Coward[p.Pid];
                    o.AllIn = ph.AllIn == p.Pid;
                }
                v.Players[i] = o;
            }

            if (g.Mode == GameMode.Deck && g.Deck != null)
                v.Deck = new DeckView
                {
                    Composition = g.Deck.Composition.Copy(),
                    MaxPlayCards = g.MaxPlayCards,
                    FinalClaim = FinalClaim(g),
                    RoundWinner = g.Deck.RoundWinner,
                    Table = g.Deck.Table,
                    Pile = g.Deck.Pile,
                    Last = g.Deck.Last != null ? new LastPlayView { Pid = g.Deck.Last.Pid, N = g.Deck.Last.Cards.Count } : null,
                };

            if (poker)
            {
                int pot = 0;
                foreach (int b in ph.Bets) pot += b;
                v.Poker = new PokerView { Stage = ph.Stage, Board = ph.Board.GetRange(0, ph.Shown), AllIn = ph.AllIn, Pot = pot };
            }

            if (me != null)
            {
                v.Hand = new List<Card>(me.Hand);
                v.CowardUsed = me.CowardUsed;
                v.Switched = ph != null && ph.Switched[pid];
                v.MyTurn = g.Phase == Phase.Turn && g.Turn == pid && me.Alive && me.Human && !g.Over;
            }
            return v;
        }
    }
}
