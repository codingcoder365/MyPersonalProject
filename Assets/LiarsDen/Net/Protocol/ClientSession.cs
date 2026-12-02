using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>
    /// Main-thread remote client. Its transport supplies authenticated host messages and discards
    /// stale-connection callbacks. This class never owns, ticks or predicts an authoritative Game.
    /// </summary>
    public sealed partial class ClientSession
    {
        readonly Action<string> send;
        readonly Action close;
        bool closed, pending;
        int lastChoice;
        readonly int[] selectedCardCounts = new int[4];
        readonly IReadOnlyList<int> selectedCardCountsView;
        static readonly IReadOnlyList<string> EmptyNames = System.Array.AsReadOnly(new string[0]);
        static readonly IReadOnlyList<ScoreEntry> EmptyScores = System.Array.AsReadOnly(new ScoreEntry[0]);

        public GameView LatestView { get; private set; }
        public string DeckRule { get; private set; } = "standard";
        public int MaxPlayCards { get; private set; } = 3;
        public string Role { get; private set; } = "watch";
        public string Punishment { get; private set; } = "revolver";
        public string Code { get; private set; } = "";
        /// <summary>Host connection identifier from welcome, not the player's seat (LatestView.Me).</summary>
        public int You { get; private set; } = -1;
        public string LastError { get; private set; }
        public IReadOnlyList<string> LobbyNames { get; private set; } = EmptyNames;
        public GameMode LobbyMode { get; private set; }
        public bool Seated { get; private set; }
        public int Waiting { get; private set; }
        public bool FillEmptySeats { get; private set; } = true;
        public int LobbyHumans { get; private set; }
        public bool LobbyCanStart { get; private set; }
        public IReadOnlyList<ScoreEntry> Scores { get; private set; } = EmptyScores;
        public int Matches { get; private set; }
        /// <summary>Four public cosmetic counts supplied outside GameView, never card indices or ranks.</summary>
        public IReadOnlyList<int> SelectedCardCounts => selectedCardCountsView;
        /// <summary>Local revision, including lobby/rematch resets; Core's version is LatestView.Version.</summary>
        public int Version { get; private set; }
        public bool Connected { get; private set; }
        public bool ActionPending => pending;
        public bool CanAct => Connected && !closed && !pending && Role == "player" && LatestView != null && LatestView.MyTurn;

        public event Action<GameView> StateReceived;
        public event Action LobbyReceived, Welcomed, Disconnected;
        public event Action<string> ErrorReceived;

        public ClientSession(Action<string> send, Action close = null)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send)); this.close = close;
            selectedCardCountsView = Array.AsReadOnly(selectedCardCounts);
        }

        public bool SendHello(string name, string emoji, string id, string code)
        {
            string cleaned = Protocol.CleanCode(code);
            if (cleaned.Length != 4 || string.IsNullOrEmpty(id) || id.Length > 64) return Fail("Invalid room identity.");
            closed = false; Connected = false; You = -1; Code = cleaned;
            ResetSocial();
            ResetRoomMetadata();
            ClearView(); LastError = null; Punishment = "revolver"; Version++;
            return Send(new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", cleaned)
                .Prop("name", Protocol.CleanName(name)).Prop("emoji", Protocol.CleanEmoji(emoji)).Prop("id", id).EndObject().ToString());
        }

        public bool Receive(string json)
        {
            if (closed) return false;
            if (json == null || json.Length > ViewReader.MaxJsonCharacters) return Fail("Incoming message exceeds its limit.");
            var d = JsonReader.TryParseObject(json);
            if (d == null) return Fail("Invalid host message.");
            try
            {
                string op = ViewReader.Text(ViewReader.Required(d, "op"), "op", 16);
                if (op == "welcome")
                {
                    string code = RoomCode(ViewReader.Required(d, "code"));
                    int you = ViewReader.Integer(ViewReader.Required(d, "you"), "you", 0, int.MaxValue);
                    if (Code.Length != 0 && code != Code) throw ViewReader.Bad("welcome room");
                    var phone = ReadPhoneMetadata(d);
                    string deckRule = ReadDeckRule(d);
                    int maximum = ViewReader.ReadMaxPlayCards(d);
                    Code = code; You = you; Connected = true; LastError = null; Version++;
                    ApplyPhoneMetadata(phone); DeckRule = deckRule; MaxPlayCards = maximum;
                    Welcomed?.Invoke(); return true;
                }
                if (op == "reject" || op == "replaced")
                {
                    string reason = ViewReader.Text(ViewReader.Required(d, "reason"), "reason", 2048);
                    End(reason, true); return true;
                }
                if (!Connected) return Fail("Host welcome has not arrived.");
                if (op == "emote" || op == "chat") return ReceiveSocial(d, op);
                if (op == "err")
                {
                    string reason = ViewReader.Text(ViewReader.Required(d, "e"), "error", 2048);
                    pending = false; Fail(reason); return true;
                }
                if (op == "lobby")
                {
                    string code = RoomCode(ViewReader.Required(d, "code"));
                    if (code != Code) throw ViewReader.Bad("lobby room");
                    string mode = ViewReader.Text(ViewReader.Required(d, "mode"), "mode", 8);
                    if (mode != "deck" && mode != "poker") throw ViewReader.Bad("mode");
                    string punishment = ReadPunishment(d);
                    bool seated = ViewReader.Boolean(ViewReader.Required(d, "seated"), "seated");
                    int waiting = ViewReader.Integer(ViewReader.Required(d, "waiting"), "waiting", 0, 32768);
                    var names = new List<string>();
                    foreach (var item in ViewReader.Array(ViewReader.Required(d, "names"), "names", 4))
                        names.Add(ViewReader.Text(item, "lobby name", 80));
                    var metadata = ReadRoomMetadata(d);
                    int humans = d.ContainsKey("humans") ? ViewReader.Integer(d["humans"], "humans", 0, 4) : names.Count;
                    bool canStart = d.ContainsKey("canStart") ? ViewReader.Boolean(d["canStart"], "canStart") : humans >= (metadata.Fill ? 1 : 2);
                    ClearView(); LobbyNames = names.AsReadOnly(); LobbyMode = mode == "deck" ? GameMode.Deck : GameMode.Poker;
                    ApplyRoomMetadata(metadata); LobbyHumans = humans; LobbyCanStart = canStart;
                    Punishment = punishment; Seated = seated; Waiting = waiting; LastError = null; Version++;
                    LobbyReceived?.Invoke(); return true;
                }
                if (op == "state")
                {
                    string role = ViewReader.Text(ViewReader.Required(d, "role"), "role", 8);
                    if (role != "player" && role != "watch") throw ViewReader.Bad("role");
                    string punishment = ReadPunishment(d);
                    if (!ViewReader.TryRead(ViewReader.Required(d, "v"), out var view, out var error)) throw new FormatException(error);
                    if ((role == "watch") != (view.Me < 0)) throw ViewReader.Bad("role/view privacy");
                    int[] choices = ReadChoices(d, view);
                    var metadata = ReadRoomMetadata(d);
                    if (view.Deck != null && view.Deck.Composition.IsStandard != (metadata.DeckRule == "standard"))
                        throw ViewReader.Bad("deck rule/composition mismatch");
                    if (view.Deck != null && view.Deck.MaxPlayCards != metadata.MaxPlayCards) throw ViewReader.Bad("play limit/view mismatch");
                    if (LatestView != null && view.Version < LatestView.Version) return false;
                    if (LatestView == null || view.Version != LatestView.Version || view.Me != LatestView.Me) pending = false;
                    if (!view.MyTurn || LatestView == null || !SameChoiceContext(LatestView, view)) lastChoice = 0;
                    LatestView = view; Role = role; Punishment = punishment; LastError = null; Version++;
                    ApplyRoomMetadata(metadata);
                    Array.Copy(choices, selectedCardCounts, 4);
                    StateReceived?.Invoke(view); return true;
                }
                return Fail("Unknown host message.");
            }
            catch (FormatException ex) { return Fail(ex.Message); }
        }

        public bool SendAction(GameAction action)
        {
            if (!CanAct || action == null) return false;
            var v = LatestView;
            if (v.Mode == GameMode.Deck)
            {
                bool final = v.Deck != null && v.Deck.FinalClaim >= 0;
                if (action.Type == ActionType.Accept) { if (!final) return false; }
                else if (action.Type != ActionType.Play && action.Type != ActionType.Liar) return false;
                if (final && action.Type == ActionType.Play) return false;
                if (action.Type == ActionType.Play)
                {
                    if (action.Indices == null || action.Indices.Length < 1 || action.Indices.Length > (v.Deck?.MaxPlayCards ?? 3)) return false;
                    var distinct = new HashSet<int>();
                    foreach (int i in action.Indices) if (i < 0 || i >= v.Hand.Count || !distinct.Add(i)) return false;
                }
            }
            else
            {
                if (action.Type < ActionType.Call || action.Type > ActionType.Switch) return false;
                if (action.Type == ActionType.Switch && (action.Index < 0 || action.Index >= v.Hand.Count)) return false;
            }
            if (lastChoice != 0 && !SendChoice(0)) return false;
            // Set pending before calling the transport: in-process adapters may reply synchronously.
            pending = true; lastChoice = 0;
            if (Send("{\"op\":\"act\",\"a\":" + Protocol.ActionJson(action) + "}")) return true;
            pending = false; return false;
        }

        public bool SendChoice(int count)
        {
            if (count < 0 || count > 5 || !Connected || closed) return false;
            if (count > 0 && (!CanAct || count > LatestView.Hand.Count || count > (LatestView.Mode == GameMode.Deck ? LatestView.Deck?.MaxPlayCards ?? 3 : 1))) return false;
            if (count > 0 && LatestView.Mode == GameMode.Deck && LatestView.Deck?.FinalClaim >= 0) return false;
            if (count == lastChoice) return true;
            if (Role != "player") return false;
            int previous = lastChoice; lastChoice = count;
            if (Send(new JsonWriter().BeginObject().Prop("op", "choice").Prop("count", count).EndObject().ToString())) return true;
            lastChoice = previous; return false;
        }

        public void Disconnect() => End(null, true);
        public void TransportDisconnected(string reason = null) => End(reason, false);

        void End(string reason, bool closeTransport)
        {
            if (closed) return;
            closed = true; Connected = false; You = -1; ClearView(); Version++;
            ResetRoomMetadata();
            ResetSocial();
            if (reason != null) { LastError = reason; ErrorReceived?.Invoke(reason); }
            try { if (closeTransport) close?.Invoke(); }
            finally { Disconnected?.Invoke(); }
        }

        void ClearView()
        {
            LatestView = null; Role = "watch"; pending = false; lastChoice = 0; LobbyNames = EmptyNames; Seated = false; Waiting = 0;
            Array.Clear(selectedCardCounts, 0, selectedCardCounts.Length);
        }

        sealed class RoomMetadata
        {
            public bool Fill;
            public int Matches;
            public IReadOnlyList<ScoreEntry> Scores;
            public PhoneMetadata Phone;
            public string DeckRule;
            public int MaxPlayCards;
        }

        static RoomMetadata ReadRoomMetadata(Dictionary<string, object> d)
        {
            var result = new RoomMetadata { Fill = !d.ContainsKey("fillEmptySeats") || ViewReader.Boolean(d["fillEmptySeats"], "fillEmptySeats"),
                Matches = d.ContainsKey("matches") ? ViewReader.Integer(d["matches"], "matches", 0, int.MaxValue) : 0, Scores = EmptyScores,
                Phone = ReadPhoneMetadata(d), DeckRule = ReadDeckRule(d), MaxPlayCards = ViewReader.ReadMaxPlayCards(d) };
            if (!d.ContainsKey("scores")) return result;
            var rows = new List<ScoreEntry>();
            var ids = new HashSet<int>();
            long totalWins = 0;
            foreach (var raw in ViewReader.Array(d["scores"], "scores", SessionScores.MaxPublicRows))
            {
                var row = ViewReader.Object(raw, "score");
                foreach (var key in row.Keys)
                    if (key != "id" && key != "name" && key != "emoji" && key != "wins" && key != "human" && key != "points" && key != "awards")
                        throw ViewReader.Bad("score field");
                int id = ViewReader.Integer(ViewReader.Required(row, "id"), "score id", 1, int.MaxValue);
                if (!ids.Add(id)) throw ViewReader.Bad("duplicate score id");
                int wins = ViewReader.Integer(ViewReader.Required(row, "wins"), "wins", 0, result.Matches);
                totalWins += wins;
                // Optional (older hosts omit them): placement points are bounded per finished match; awards are short titles.
                long maxPoints = (long)result.Matches * SessionScores.MaxPointsPerIdentityPerMatch;
                int points = row.ContainsKey("points")
                    ? ViewReader.Integer(row["points"], "score points", 0, (int)Math.Min(int.MaxValue, maxPoints)) : 0;
                List<string> awards = null;
                if (row.ContainsKey("awards"))
                {
                    awards = new List<string>();
                    foreach (var award in ViewReader.Array(row["awards"], "score awards", SessionScores.MaxAwardsPerRow))
                        awards.Add(ViewReader.Text(award, "score award", 40));
                }
                rows.Add(new ScoreEntry(id, ViewReader.Text(ViewReader.Required(row, "name"), "score name", 80),
                    ViewReader.Text(ViewReader.Required(row, "emoji"), "score emoji", 32), wins,
                    ViewReader.Boolean(ViewReader.Required(row, "human"), "score human"), points, awards?.AsReadOnly()));
            }
            if (totalWins > result.Matches) throw ViewReader.Bad("score total");
            result.Scores = rows.AsReadOnly();
            return result;
        }

        void ApplyRoomMetadata(RoomMetadata value)
        { DeckRule = value.DeckRule; MaxPlayCards = value.MaxPlayCards; FillEmptySeats = value.Fill; Matches = value.Matches; Scores = value.Scores; ApplyPhoneMetadata(value.Phone); }
        void ResetRoomMetadata()
        { DeckRule = "standard"; MaxPlayCards = 3; FillEmptySeats = true; Matches = LobbyHumans = 0; LobbyCanStart = false; Scores = EmptyScores; ResetPhoneMetadata(); }

        bool Send(string text)
        {
            try { send(text); return true; }
            catch (Exception) { return Fail("The connection could not send the message."); }
        }
        bool Fail(string reason) { LastError = reason; Version++; ErrorReceived?.Invoke(reason); return false; }
        static string RoomCode(object raw)
        { string s = ViewReader.Text(raw, "room code", 4); if (s.Length != 4 || s != Protocol.CleanCode(s)) throw ViewReader.Bad("room code"); return s; }
        static string ReadDeckRule(Dictionary<string, object> d)
        {
            if (!d.ContainsKey("deckRule")) return "standard";
            string rule = ViewReader.Text(d["deckRule"], "deck rule", 16);
            if (rule != "standard" && rule != "shifty") throw ViewReader.Bad("deck rule");
            return rule;
        }
        static string ReadPunishment(Dictionary<string, object> d)
        {
            if (!d.ContainsKey("punishment")) return "revolver";
            string s = ViewReader.Text(d["punishment"], "punishment", 16);
            if (s != "moonshine" && s != "revolver") throw ViewReader.Bad("punishment");
            return s;
        }
        static int[] ReadChoices(Dictionary<string, object> d, GameView view)
        {
            var result = new int[4];
            if (!d.TryGetValue("choices", out var raw)) return result;
            var values = ViewReader.Array(raw, "selection counts", 4);
            if (values.Count != 4) throw ViewReader.Bad("selection counts");
            int maximum = view.Mode == GameMode.Deck ? view.Deck?.MaxPlayCards ?? 3 : 1;
            for (int i = 0; i < 4; i++) result[i] = ViewReader.Integer(values[i], "selection count", 0, maximum);
            return result;
        }
        static bool SameChoiceContext(GameView a, GameView b)
        {
            if (a.Me != b.Me || a.Mode != b.Mode || a.Turn != b.Turn || a.Phase != b.Phase || a.Over != b.Over ||
                a.Switched != b.Switched || a.Poker?.Stage != b.Poker?.Stage || a.Hand?.Count != b.Hand?.Count) return false;
            if (a.Hand != null) for (int i = 0; i < a.Hand.Count; i++) if (a.Hand[i] != b.Hand[i]) return false;
            return true;
        }
    }
}
