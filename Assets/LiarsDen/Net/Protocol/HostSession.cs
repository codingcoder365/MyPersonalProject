using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>How a <see cref="HostSession"/> talks to its clients (the LAN phone server now, Steam P2P later).</summary>
    public interface IPeerTransport
    {
        /// <summary>Send one text message to one connection. Must be safe to call from the main thread at any time.</summary>
        void Send(int connection, string text);

        /// <summary>Drop a connection.</summary>
        void Close(int connection);
    }

    /// <summary>
    /// The host's room: lobby, seating, the authoritative game, and per-seat view delivery (port of the host half of
    /// the web prototype's app.js). Transport-agnostic and single-threaded: call everything from one thread.
    ///
    /// Rules:
    /// <list type="bullet">
    /// <item>Clients join with the 4-letter room code. Up to 4 humans sit: the host's own seat (if
    /// <see cref="HostPlays"/>) then clients in join order. Everyone else watches with the spectator view.</item>
    /// <item>Each seated client receives only its own <see cref="GameEngine.View"/>. Nothing private is broadcast.</item>
    /// <item>A client that drops gets <see cref="ReconnectGraceMs"/> to come back with the same client id (phones
    /// lock their screens); after that a bot takes the seat (<see cref="GameEngine.Botify"/>).</item>
    /// </list>
    /// </summary>
    public sealed partial class HostSession
    {
        public sealed class Peer
        {
            public int Connection = -1;
            public string ClientId;
            public string Name;
            public string Emoji;
            public bool Connected;
            public long AwaySince;
            /// <summary>Seat in the running game, or -1 (lobby, spectator, or replaced by a bot).</summary>
            public int Seat = -1;
            internal string ScoreIdentity;
        }

        readonly IPeerTransport transport;
        readonly Random rng;
        readonly List<Peer> peers = new List<Peer>();
        readonly Dictionary<int, Peer> byConnection = new Dictionary<int, Peer>();
        long lastPush = long.MinValue / 2, lastLobbyPush = long.MinValue / 2;
        bool dirty;
        readonly int[] selectedCardCounts = new int[4];
        readonly IReadOnlyList<int> selectedCardCountsView;
        readonly List<Card> selectionHand = new List<Card>();
        List<Card> selectionHandSource;
        Game selectionGame;
        int selectionTurn = -1, selectionStage = -1, selectionVersion;
        Phase selectionPhase;
        bool selectionDirty;
        GameMode mode = GameMode.Deck;
        bool hostPlays;
        bool fillEmptySeats = true;
        string deckRule = "standard";
        int maxPlayCards = 3;
        readonly SessionScores scores = new SessionScores();
        int guestIdentity;
        string hostName = "Host";
        string hostEmoji = "🦝";
        string punishment = "revolver";

        /// <summary>How long a dropped player has to reconnect before a bot takes their seat.</summary>
        public long ReconnectGraceMs = 10000;
        /// <summary>Minimum gap between state pushes (they're coalesced), and the keep-alive resend interval.</summary>
        public long PushIntervalMs = 100, KeepAliveMs = 2000;

        public string Code { get; }
        public Game Game { get; private set; }
        public bool InGame => Game != null;
        /// <summary>The seat this screen plays (0 when <see cref="HostPlays"/>), or -1 for TV / stream mode.</summary>
        public int HostSeat { get; private set; } = -1;
        /// <summary>Bumped whenever the lobby (or who's connected) changes, so the host screen knows to redraw.</summary>
        public int LobbyVersion { get; private set; }
        public IReadOnlyList<Peer> Peers => peers;
        public IReadOnlyList<ScoreEntry> Scores { get { scores.Record(Game); return scores.Rows; } }
        public int Matches { get { scores.Record(Game); return scores.Matches; } }

        /// <summary>Frozen during a match. False leaves unused slots empty and forfeits expired departures.</summary>
        public bool FillEmptySeats
        {
            get => fillEmptySeats;
            set { if (!InGame && !BriefingActive && fillEmptySeats != value) { fillEmptySeats = value; LobbyChanged(); } }
        }
        /// <summary>Public Deck preset, frozen during the briefing/match and retained for the next Deck rematch.</summary>
        public string DeckRule
        {
            get => deckRule;
            set {
                if (InGame || BriefingActive || value != "standard" && value != "shifty" || value == deckRule) return;
                deckRule = value; LobbyChanged();
            }
        }
        /// <summary>Deck-only per-action limit, frozen with the room rules. Poker always retains its own actions.</summary>
        public int MaxPlayCards
        {
            get => maxPlayCards;
            set { if (!InGame && !BriefingActive && (value == 3 || value == 5) && value != maxPlayCards) { maxPlayCards = value; LobbyChanged(); } }
        }
        /// <summary>Host-local cosmetic intent only; no indices/ranks and never included in client views.</summary>
        public IReadOnlyList<int> SelectedCardCounts { get { RefreshSelections(); return selectedCardCountsView; } }
        public int SelectionVersion { get { RefreshSelections(); return selectionVersion; } }
        public int SelectedCardCount(int seat) { RefreshSelections(); return seat >= 0 && seat < 4 ? selectedCardCounts[seat] : 0; }

        public HostSession(IPeerTransport transport, Random rng = null, string code = null)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.rng = rng ?? new Random();
            selectedCardCountsView = Array.AsReadOnly(selectedCardCounts);
            Code = code ?? Protocol.MakeCode(this.rng);
        }

        public GameMode Mode
        {
            get => mode;
            set { if (!InGame && !BriefingActive && mode != value) { mode = value; LobbyChanged(); } }
        }

        /// <summary>Public cosmetic host choice, frozen while a game is running. Never changes Core.</summary>
        public string Punishment
        {
            get => punishment;
            set
            {
                if (InGame || BriefingActive || (value != "moonshine" && value != "revolver") || value == punishment) return;
                punishment = value;
                LobbyChanged();
            }
        }

        /// <summary>True: this screen is also a player (seat 0). False: TV / stream mode, everyone plays on phones.</summary>
        public bool HostPlays
        {
            get => hostPlays;
            set { if (hostPlays != value) { hostPlays = value; LobbyChanged(); } }
        }

        public string HostName
        {
            get => hostName;
            set { var n = Protocol.CleanName(value); if (n != hostName) { hostName = n; LobbyChanged(); } }
        }

        /// <summary>Host's chosen original cast avatar, frozen with the seats while playing.</summary>
        public string HostEmoji
        {
            get => hostEmoji;
            set
            {
                if (InGame) return;
                string cleaned = Protocol.CleanEmoji(value);
                if (cleaned != hostEmoji) { hostEmoji = cleaned; LobbyChanged(); }
            }
        }

        /// <summary>Clients who'd be seated if the game started now (join order, up to the free seats).</summary>
        public List<Peer> SeatedInLobby()
        {
            int free = hostPlays ? 3 : 4;
            var list = new List<Peer>(4);
            foreach (var p in peers) if (p.Connected && list.Count < free) list.Add(p);
            return list;
        }

        /// <summary>Names at the table if the game started now (host first if playing).</summary>
        public List<string> LobbyNames()
        {
            var names = new List<string>(4);
            if (hostPlays) names.Add(hostName);
            foreach (var p in SeatedInLobby()) names.Add(p.Name);
            return names;
        }

        public int HumansInLobby => (hostPlays ? 1 : 0) + SeatedInLobby().Count;

        /// <summary>At least one seated human must actually be connected when starting.</summary>
        public bool CanStart => !InGame && HumansInLobby >= (fillEmptySeats ? 1 : 2);

        // ---------- transport events ----------

        public void OnMessage(int connection, string text, long now) => OnMessage(connection,text,now,now);

        void OnMessage(int connection, string text, long now, long receivedAt)
        {
            if (text == null || text.Length > 32768) return;
            var m = JsonReader.TryParseObject(text);
            if (m == null || !m.TryGetValue("op", out var opObj) || !(opObj is string op)) return;
            if (op == "hello") Hello(connection, m, now, receivedAt);
            else if (op == "act") ClientAct(connection, m, now);
            else if (op == "choice") ClientChoice(connection, m);
            else if (op == "emote" || op == "chat") ClientSocial(connection, m, op, now);
            else if (op == "room") ClientRoomCommand(connection, m, now);
        }

        public void OnDisconnected(int connection, long now)
        {
            if (!byConnection.TryGetValue(connection, out var p)) return;
            byConnection.Remove(connection);
            if (p.Connection != connection) return; // an older socket of a peer who already reconnected
            p.Connection = -1;
            p.Connected = false;
            p.AwaySince = now;
            RefreshReconnectReservation(p);
            SetSelection(p.Seat, 0);
            LobbyChanged();
        }

        void Hello(int connection, Dictionary<string, object> m, long now, long receivedAt)
        {
            // A queued hello may be processed well after it reached the socket during a host stall.
            // Recheck its own deadline after earlier disconnect events; unrelated pending hellos stay reserved.
            m.TryGetValue("id",out var pendingId);
            m.TryGetValue("code",out var pendingCode);
            var pending = pendingId is string idText && idText.Length > 0
                ? peers.Find(x=>x.ClientId == (idText.Length > 64 ? idText.Substring(0,64) : idText)) : null;
            bool timely = pending != null && !pending.Connected && Protocol.CleanCode(pendingCode) == Code
                && receivedAt >= pending.AwaySince && receivedAt - pending.AwaySince < ReconnectGraceMs;
            bool temporaryReservation = timely && pendingReconnectPeers.Add(pending);
            ExpireDisconnected(now); // late receipts retain the existing ten-second policy
            if (temporaryReservation) pendingReconnectPeers.Remove(pending);
            if (byConnection.ContainsKey(connection)) return;
            m.TryGetValue("code", out var code);
            if (Protocol.CleanCode(code) != Code)
            {
                transport.Send(connection, new JsonWriter().BeginObject().Prop("op", "reject")
                    .Prop("reason", "That’s not the room code on the TV.").EndObject().ToString());
                transport.Close(connection);
                return;
            }
            // Another queued, timely hello may reserve this identity. A late connection must neither
            // invalidate that reservation nor inherit the protected private seat.
            if(pending != null && !pending.Connected && !timely && pendingReconnectPeers.Contains(pending))
            {
                transport.Send(connection,new JsonWriter().BeginObject().Prop("op","reject")
                    .Prop("reason","That connection is out of date. Rejoin the room.").EndObject().ToString());
                transport.Close(connection);
                return;
            }
            m.TryGetValue("name", out var name);
            m.TryGetValue("emoji", out var emoji);
            m.TryGetValue("id", out var idObj);
            string clientId = idObj is string id && id.Length > 0 ? (id.Length > 64 ? id.Substring(0, 64) : id) : null;

            Peer p = clientId != null ? peers.Find(x => x.ClientId == clientId) : null;
            if (p != null)
            {
                SetSelection(p.Seat, 0); // a replacement tab starts with no local selection
                // Same device coming back (screen lock, Wi-Fi blip, page reload): it keeps its place and seat.
                if (p.Connected && p.Connection != connection)
                {
                    byConnection.Remove(p.Connection);
                    // localStorage is shared by tabs: tell the old tab to stop retrying, or both tabs
                    // would repeatedly reconnect and replace one another's socket.
                    transport.Send(p.Connection, new JsonWriter().BeginObject().Prop("op", "replaced")
                        .Prop("reason", "You joined this room in another tab. Continue there, or join here again.").EndObject().ToString());
                    transport.Close(p.Connection);
                }
                if (!InGame)
                {
                    p.Name = Protocol.CleanName(name);
                    p.Emoji = Protocol.CleanEmoji(emoji);
                }
            }
            else
            {
                p = new Peer { ClientId = clientId, Name = Protocol.CleanName(name), Emoji = Protocol.CleanEmoji(emoji),
                    ScoreIdentity = clientId != null ? "human:" + clientId : "guest:" + (++guestIdentity) };
                peers.Add(p);
            }
            p.Connection = connection;
            p.Connected = true;
            p.AwaySince = 0;
            byConnection[connection] = p;
            RefreshPhoneHost();
            var welcome = new JsonWriter().BeginObject().Prop("op", "welcome").Prop("code", Code).Prop("you", connection);
            WritePhoneControls(welcome, p);
            welcome.Prop("deckRule", deckRule).Prop("maxPlayCards", maxPlayCards);
            transport.Send(connection, welcome.EndObject().ToString());
            if (InGame) SendState(p, null);
            LobbyChanged();
        }

        void ClientAct(int connection, Dictionary<string, object> m, long now)
        {
            if (!byConnection.TryGetValue(connection, out var p)) return;
            if (!InGame) { SendError(p, "The game hasn’t started yet."); return; }
            if (p.Seat < 0) { SendError(p, "You’re watching this one."); return; }
            m.TryGetValue("a", out var a);
            var err = GameEngine.Act(Game, p.Seat, Protocol.ParseAction(a), now);
            if (err != null) SendError(p, err);
            else dirty = true;
            RefreshSelections();
        }

        void ClientChoice(int connection, Dictionary<string, object> message)
        {
            RefreshSelections();
            if (!byConnection.TryGetValue(connection, out var peer) || !peer.Connected || peer.Connection != connection ||
                !CanChoose(peer.Seat) || !Protocol.TryParseChoice(message, out var count)) return;
            int max = Game.Mode == GameMode.Deck ? Game.MaxPlayCards : 1;
            if (count > max || count > Game.Players[peer.Seat].Hand.Count) return;
            SetSelection(peer.Seat, count);
        }

        /// <summary>Host-screen cosmetic selection count. Never card identities or a Core action.</summary>
        public bool SetLocalChoice(int count)
        {
            RefreshSelections();
            if (count < 0 || count > 5 || HostSeat < 0 || HostSeat > 3) return false;
            if (count != 0 && (!CanChoose(HostSeat) || count > Game.Players[HostSeat].Hand.Count ||
                count > (Game.Mode == GameMode.Deck ? Game.MaxPlayCards : 1))) return false;
            SetSelection(HostSeat, count);
            return true;
        }

        bool CanChoose(int seat)
        {
            if (Game == null || Game.Over || Game.Phase != Phase.Turn || seat < 0 || seat >= 4 || Game.Turn != seat) return false;
            var player = Game.Players[seat];
            if (!player.Human || !player.Alive) return false;
            return Game.Mode == GameMode.Deck && GameEngine.FinalClaim(Game) < 0 || (Game.Poker != null && !Game.Poker.Folded[seat] &&
                !Game.Poker.Switched[seat] && Game.Poker.AllIn < 0 && Game.Poker.Stage <= 1);
        }

        void SetSelection(int seat, int count)
        {
            if (seat < 0 || seat >= 4 || selectedCardCounts[seat] == count) return;
            selectedCardCounts[seat] = count; selectionVersion++; selectionDirty = true;
            // Retain a coalesced delivery request even if this Tick is before the push interval.
            dirty = true;
        }

        void RefreshSelections()
        {
            int turn = Game == null ? -1 : Game.Turn;
            Phase phase = Game == null ? Phase.Busy : Game.Phase;
            int stage = Game?.Poker == null ? -1 : Game.Poker.Stage;
            var hand = Game != null && turn >= 0 && turn < 4 ? Game.Players[turn].Hand : null;
            bool changed = selectionGame != Game || selectionTurn != turn || selectionPhase != phase || selectionStage != stage || selectionHandSource != hand ||
                selectionHand.Count != (hand == null ? 0 : hand.Count);
            if (!changed && hand != null)
                for (int i = 0; i < hand.Count; i++) if (!selectionHand[i].Equals(hand[i])) { changed = true; break; }
            for (int seat = 0; seat < 4; seat++) if (changed || !CanChoose(seat)) SetSelection(seat, 0);
            if (!changed) return;
            selectionGame = Game; selectionTurn = turn; selectionPhase = phase; selectionStage = stage;
            selectionHandSource = hand;
            selectionHand.Clear(); if (hand != null) selectionHand.AddRange(hand);
        }

        void SendError(Peer p, string e)
        {
            if (p.Connected)
                transport.Send(p.Connection, new JsonWriter().BeginObject().Prop("op", "err").Prop("e", e).EndObject().ToString());
        }

        // ---------- host controls ----------

        /// <summary>Start a game with the current lobby. Returns false if nobody would be playing.</summary>
        public bool Start(long now, Random gameRng = null)
        {
            ExpireDisconnected(now);
            if (!CanStart || BriefingActive) return false;
            var seated = SeatedInLobby();
            var humans = new List<HumanSeat>();
            if (hostPlays) humans.Add(new HumanSeat(hostName, hostEmoji, "@host"));
            foreach (var p in seated) humans.Add(new HumanSeat(p.Name, p.Emoji, p.ClientId ?? ("conn" + p.Connection)));
            if (humans.Count == 0) return false;

            Game = GameEngine.Create(mode, humans, now, gameRng ?? new Random(rng.Next()), fillEmptySeats,
                deckRule == "shifty" ? Core.DeckRule.Shifty : Core.DeckRule.Standard, maxPlayCards);
            HostSeat = hostPlays ? 0 : -1;
            foreach (var p in peers) p.Seat = -1;
            int seat = hostPlays ? 1 : 0;
            foreach (var p in seated) p.Seat = seat++;
            RefreshPhoneHost();
            var scoreKeys = new string[4];
            if (hostPlays) scoreKeys[0] = "host";
            foreach (var p in seated) scoreKeys[p.Seat] = p.ScoreIdentity;
            scores.Begin(Game, scoreKeys);
            RefreshSelections();
            dirty = true;
            Push(now, true);
            LobbyChanged();
            return true;
        }

        /// <summary>"Play again": everyone goes back to the lobby; players who left are dropped.</summary>
        public void BackToLobby(long now)
        {
            scores.Record(Game);
            Game = null;
            RefreshSelections();
            HostSeat = -1;
            peers.RemoveAll(p => !p.Connected);
            PruneSocialCooldowns();
            foreach (var p in peers) p.Seat = -1;
            briefingActive = false;
            RefreshPhoneHost();
            PushLobby(now);
            LobbyChanged();
        }

        /// <summary>The host screen's own action (when <see cref="HostPlays"/>).</summary>
        public string ActLocal(GameAction a, long now)
        {
            if (!InGame) return "The game hasn’t started yet.";
            if (HostSeat < 0) return "This screen is the table, not a player.";
            var err = GameEngine.Act(Game, HostSeat, a, now);
            if (err == null) dirty = true;
            RefreshSelections();
            return err;
        }

        /// <summary>
        /// Advance the game, hand expired seats to bots, and push views/lobby to clients.
        /// Returns true if the game state changed (so the host screen should redraw).
        /// </summary>
        public bool Tick(long now)
        {
            // A phone action can arrive just before Tick, without a scheduled engine step being due.
            RefreshSelections();
            bool changed = dirty || selectionDirty;
            if (ExpireDisconnected(now)) changed = true;

            if (InGame)
            {
                if (GameEngine.Tick(Game, now))
                {
                    changed = dirty = true;
                    if (Game.Over) RefreshPhoneHost();
                }
                if (scores.Record(Game)) changed = dirty = true;
                RefreshSelections();
                if ((dirty && now - lastPush >= PushIntervalMs) || now - lastPush >= KeepAliveMs) Push(now, false);
            }
            else if (now - lastLobbyPush >= KeepAliveMs) PushLobby(now);
            changed |= selectionDirty;
            selectionDirty = false;
            return changed;
        }

        bool ExpireDisconnected(long now)
        {
            bool changed = false;
            var forfeits = new List<int>();
            for (int i = peers.Count - 1; i >= 0; i--)
            {
                var p = peers[i];
                if (p.Connected || pendingReconnectPeers.Contains(p) || now - p.AwaySince < ReconnectGraceMs) continue;
                if (InGame && p.Seat >= 0)
                {
                    if (fillEmptySeats) GameEngine.Botify(Game, p.Seat, now);
                    else forfeits.Add(p.Seat);
                    SetSelection(p.Seat, 0);
                    changed = dirty = true;
                }
                ForgetSocial(p);
                peers.RemoveAt(i);
                LobbyChanged();
            }

            if (forfeits.Count > 0) GameEngine.Forfeit(Game, forfeits, now);
            RefreshPhoneHost();
            changed |= dirty;
            if (scores.Record(Game)) changed = dirty = true;
            return changed;
        }

        /// <summary>Mark the game changed outside <see cref="Tick"/> (e.g. after a host action) so clients get it soon.</summary>
        public void MarkDirty() { dirty = true; RefreshSelections(); }

        // ---------- delivery ----------

        void Push(long now, bool force)
        {
            lastPush = now;
            dirty = false;
            string watch = null;
            foreach (var p in peers)
            {
                if (!p.Connected) continue;
                if (p.Seat >= 0 || IsPhoneHost(p)) SendState(p, null);
                else SendState(p, watch ?? (watch = StateJson("watch", GameEngine.View(Game, -1))));
            }
        }

        void SendState(Peer p, string spectatorJson)
        {
            if (!p.Connected || Game == null) return;
            // Private: each seated player's view goes to that player's connection only.
            string json = p.Seat >= 0 ? StateJson("player", GameEngine.View(Game, p.Seat), p)
                : spectatorJson ?? StateJson("watch", GameEngine.View(Game, -1), p);
            transport.Send(p.Connection, json);
        }

        string StateJson(string role, GameView v, Peer recipient = null)
        {
            scores.Record(Game);
            var w = new JsonWriter().BeginObject().Prop("op", "state").Prop("role", role).Prop("punishment", punishment).Name("v");
            Protocol.WriteView(w, v);
            w.Name("choices").BeginArray();
            for (int i = 0; i < selectedCardCounts.Length; i++) w.Value(selectedCardCounts[i]);
            w.EndArray();
            WriteRoomMetadata(w, recipient);
            return w.EndObject().ToString();
        }

        void PushLobby(long now)
        {
            lastLobbyPush = now;
            var seated = SeatedInLobby();
            var names = LobbyNames();
            foreach (var p in peers)
            {
                if (!p.Connected) continue;
                var w = new JsonWriter().BeginObject().Prop("op", "lobby").Prop("code", Code).Prop("mode", Protocol.ModeName(mode)).Prop("punishment", punishment)
                    .Prop("seated", seated.Contains(p)).Prop("waiting", Math.Max(0, peers.FindAll(x => x.Connected).Count - seated.Count))
                    .Prop("humans", HumansInLobby).Prop("canStart", CanStart).Name("names").BeginArray();
                foreach (var n in names) w.Value(n);
                w.EndArray();
                WriteRoomMetadata(w, p);
                transport.Send(p.Connection, w.EndObject().ToString());
            }
        }

        void WriteRoomMetadata(JsonWriter w, Peer recipient = null)
        {
            w.Prop("fillEmptySeats", fillEmptySeats).Prop("matches", scores.Matches).Prop("deckRule", deckRule).Prop("maxPlayCards", maxPlayCards);
            Protocol.WriteScores(w, scores.Rows);
            WritePhoneControls(w, recipient);
        }

        void LobbyChanged()
        {
            LobbyVersion++;
            if (!InGame) lastLobbyPush = long.MinValue / 2; // push the new lobby on the next Tick
        }
    }
}
