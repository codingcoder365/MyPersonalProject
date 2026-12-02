using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>Strict bounded inverse of Protocol.WriteView. Never constructs an authoritative Game.</summary>
    public static class ViewReader
    {
        public const int MaxJsonCharacters = 32768;

        public static bool TryRead(string json, out GameView view, out string error)
        {
            view = null;
            if (json == null || json.Length > MaxJsonCharacters) { error = "View message exceeds its limit."; return false; }
            try { return TryRead(JsonReader.Parse(json), out view, out error); }
            catch (FormatException ex) { error = ex.Message; return false; }
        }

        public static bool TryRead(object raw, out GameView view, out string error)
        {
            view = null;
            try { var parsed = Read(raw); view = parsed; error = null; return true; }
            catch (FormatException ex) { error = ex.Message; return false; }
        }

        static GameView Read(object raw)
        {
            var d = Object(raw, "view");
            Keys(d, "mode", "v", "turn", "phase", "msg", "house", "bubbles", "fx", "over", "result", "me", "scene", "players", "deck", "poker", "hand", "cowardUsed", "switched", "myTurn");
            string mode = Text(Required(d, "mode"), "mode", 8);
            var v = new GameView { Mode = mode == "deck" ? GameMode.Deck : mode == "poker" ? GameMode.Poker : throw Bad("mode"),
                Version = Integer(Required(d, "v"), "v", 0, int.MaxValue), Turn = Integer(Required(d, "turn"), "turn", 0, 3),
                Me = Integer(Required(d, "me"), "me", -1, 3), Message = Text(Required(d, "msg"), "msg", 2048, true),
                House = Text(Required(d, "house"), "house", 2048, true), Over = Boolean(Required(d, "over"), "over") };
            string phase = Text(Required(d, "phase"), "phase", 8);
            v.Phase = phase == "turn" ? Phase.Turn : phase == "busy" ? Phase.Busy : phase == "over" ? Phase.Over : throw Bad("phase");
            if (v.Over != (v.Phase == Phase.Over)) throw Bad("over/phase");

            if (Optional(d, "deck") != null)
            {
                if (v.Mode != GameMode.Deck) throw Bad("deck mode");
                var deck = Object(d["deck"], "deck"); Keys(deck, "table", "pile", "last", "composition", "maxPlayCards", "finalClaim", "roundWinner");
                v.Deck = new DeckView { Table = Table(Required(deck, "table")), Pile = Integer(Required(deck, "pile"), "pile", 0, 20),
                    Composition = deck.ContainsKey("composition") ? ReadComposition(deck["composition"]) : new DeckComposition(),
                    MaxPlayCards = ReadMaxPlayCards(deck) };
                if (Required(deck, "last") != null)
                {
                    var last = Object(deck["last"], "last"); Keys(last, "pid", "n");
                    v.Deck.Last = new LastPlayView { Pid = Seat(last, "pid"), N = Integer(Required(last, "n"), "n", 1, v.Deck.MaxPlayCards) };
                }
            }
            if (Optional(d, "poker") != null)
            {
                if (v.Mode != GameMode.Poker) throw Bad("poker mode");
                var poker = Object(d["poker"], "poker"); Keys(poker, "stage", "board", "allin", "pot");
                v.Poker = new PokerView { Stage = Integer(Required(poker, "stage"), "stage", 0, 3),
                    Board = Cards(Required(poker, "board"), GameMode.Poker, 5),
                    AllIn = Integer(Required(poker, "allin"), "allin", -1, 3), Pot = Integer(Required(poker, "pot"), "pot", 0, 32) };
                int[] shown = { 0, 3, 4, 5 };
                if (v.Poker.Board.Count != shown[v.Poker.Stage]) throw Bad("face-up board stage");
            }
            var players = Array(Required(d, "players"), "players", 4);
            if (players.Count != 4) throw Bad("four player slots"); // Dead seats remain present in the shipped game.
            v.Players = new PlayerView[4];
            for (int i = 0; i < 4; i++)
            {
                var p = Object(players[i], "player");
                Keys(p, "pid", "name", "emoji", "human", "alive", "cards", "shots", "bet", "folded", "coward", "allin", "participating");
                var player = new PlayerView { Pid = Seat(p, "pid"), Name = Text(Required(p, "name"), "name", 80),
                    Participating = !p.ContainsKey("participating") || Boolean(p["participating"], "participating"),
                    Emoji = Text(Required(p, "emoji"), "emoji", 32), Human = Boolean(Required(p, "human"), "human"),
                    Alive = Boolean(Required(p, "alive"), "alive"), Cards = Integer(Required(p, "cards"), "cards", 0, v.Mode == GameMode.Deck ? 5 : 2),
                    Shots = Integer(Required(p, "shots"), "shots", 0, 5) };
                if (player.Pid != i) throw Bad("player ordering");
                if (v.Poker != null)
                {
                    player.Bet = Integer(Required(p, "bet"), "bet", 0, 8);
                    player.Folded = Boolean(Required(p, "folded"), "folded");
                    player.Coward = Boolean(Required(p, "coward"), "coward");
                    player.AllIn = Boolean(Required(p, "allin"), "allin");
                }
                else if (p.ContainsKey("bet") || p.ContainsKey("folded") || p.ContainsKey("coward") || p.ContainsKey("allin")) throw Bad("unexpected poker player fields");
                if (!player.Participating && (player.Alive || player.Human || player.Cards != 0 || player.Shots != 0 ||
                    player.Bet != 0 || player.Folded || player.Coward || player.AllIn)) throw Bad("inactive player slot");
                v.Players[i] = player;
            }
            if (v.Deck != null)
            {
                int expected = -1;
                var last = v.Deck.Last;
                if (!v.Over && v.Phase == Phase.Turn && v.Deck.MaxPlayCards == 5 && last != null && last.Pid != v.Turn)
                {
                    var player = v.Players[last.Pid];
                    if (player.Participating && player.Alive && player.Cards == 0) expected = last.Pid;
                }
                var fields = Object(d["deck"], "deck");
                v.Deck.FinalClaim = fields.ContainsKey("finalClaim") ? Integer(fields["finalClaim"], "final claimant", -1, 3) : expected;
                if (v.Deck.FinalClaim != expected) throw Bad("final claimant public state");
                v.Deck.RoundWinner = fields.ContainsKey("roundWinner") ? Integer(fields["roundWinner"], "round winner", -1, 3) : -1;
                if (v.Deck.RoundWinner >= 0)
                {
                    var winner = v.Players[v.Deck.RoundWinner];
                    if (v.Deck.MaxPlayCards != 5 || v.Phase == Phase.Turn || last == null || last.Pid != winner.Pid ||
                        !winner.Participating || !winner.Alive || winner.Cards != 0) throw Bad("round winner public state");
                }
            }
            var bubbles = Object(Required(d, "bubbles"), "bubbles");
            if (bubbles.Count > 4) throw Bad("bubbles");
            v.Bubbles = new Bubble[4];
            foreach (var pair in bubbles)
            {
                if (pair.Key.Length != 1 || pair.Key[0] < '0' || pair.Key[0] > '3') throw Bad("bubble seat");
                var b = Object(pair.Value, "bubble"); Keys(b, "t", "n");
                v.Bubbles[pair.Key[0] - '0'] = new Bubble { Text = Text(Required(b, "t"), "bubble text", 1024), N = Integer(Required(b, "n"), "bubble n", 0, int.MaxValue) };
            }
            if (Required(d, "fx") != null)
            {
                var fx = Object(d["fx"], "fx"); Keys(fx, "name", "n");
                string name = Text(Required(fx, "name"), "fx name", 16);
                if (!Enum.TryParse(name, true, out FxKind kind) || !Enum.IsDefined(typeof(FxKind), kind) || Protocol.FxName(kind) != name) throw Bad("fx name");
                v.Fx = new FxEvent { Kind = kind, N = Integer(Required(fx, "n"), "fx n", 0, int.MaxValue) };
            }
            if (Required(d, "result") != null)
            {
                var result = Object(d["result"], "result"); Keys(result, "winner", "name", "emoji");
                v.Result = new GameResult { Winner = Integer(Required(result, "winner"), "winner", -1, 3),
                    Name = Text(Required(result, "name"), "result name", 80), Emoji = Text(Required(result, "emoji"), "result emoji", 32) };
            }
            if (v.Over != (v.Result != null)) throw Bad("game result phase");
            if (v.Result != null && v.Result.Winner >= 0 && !v.Players[v.Result.Winner].Participating) throw Bad("inactive winner");
            if (v.Phase == Phase.Turn && !v.Players[v.Turn].Participating) throw Bad("inactive turn");
            v.Scene = Required(d, "scene") == null ? null : ReadScene(d["scene"], v.Mode, v.Deck?.MaxPlayCards ?? 3);
            if (v.Me < 0)
            {
                if (d.ContainsKey("hand") || d.ContainsKey("cowardUsed") || d.ContainsKey("switched") || d.ContainsKey("myTurn")) throw Bad("spectator private fields");
            }
            else
            {
                if (!v.Players[v.Me].Participating) throw Bad("inactive private seat");
                v.Hand = Cards(Required(d, "hand"), v.Mode, v.Mode == GameMode.Deck ? 5 : 2);
                v.CowardUsed = Boolean(Required(d, "cowardUsed"), "cowardUsed");
                v.Switched = Boolean(Required(d, "switched"), "switched");
                v.MyTurn = Boolean(Required(d, "myTurn"), "myTurn");
                if (v.Hand.Count != v.Players[v.Me].Cards) throw Bad("private hand count");
                if (v.MyTurn && (v.Over || v.Phase != Phase.Turn || v.Turn != v.Me || !v.Players[v.Me].Alive || !v.Players[v.Me].Human)) throw Bad("myTurn");
            }
            return v;
        }

        static DeckComposition ReadComposition(object raw)
        {
            var mix = Object(raw, "deck composition"); Keys(mix, "K", "Q", "A", "J");
            int k = Integer(Required(mix, "K"), "king copies", 4, 8);
            int q = Integer(Required(mix, "Q"), "queen copies", 4, 8);
            int a = Integer(Required(mix, "A"), "ace copies", 4, 8);
            int j = Integer(Required(mix, "J"), "joker copies", 2, 2);
            int[] ranks = { k, q, a }; System.Array.Sort(ranks);
            if (!(k == 6 && q == 6 && a == 6) && !(ranks[0] == 4 && ranks[1] == 6 && ranks[2] == 8))
                throw Bad("deck composition");
            return new DeckComposition(k, q, a, j);
        }

        internal static int ReadMaxPlayCards(Dictionary<string, object> fields)
        {
            if (!fields.ContainsKey("maxPlayCards")) return 3;
            int value = Integer(fields["maxPlayCards"], "maximum play cards", 3, 5);
            if (value != 3 && value != 5) throw Bad("maximum play cards");
            return value;
        }

        static Scene ReadScene(object raw, GameMode mode, int maxPlayCards)
        {
            var d = Object(raw, "scene");
            var s = new Scene { Id = Integer(Required(d, "id"), "scene id", 0, int.MaxValue) };
            switch (Text(Required(d, "kind"), "scene kind", 16))
            {
                case "pull":
                    s.Kind = SceneKind.Pull; s.Pid = Seat(d, "pid");
                    s.Why = Text(Required(d, "why"), "why", 512); s.Odds = Text(Required(d, "odds"), "odds", 128);
                    string stage = Text(Required(d, "stage"), "pull stage", 8);
                    if (stage == "spin") { s.Stage = PullStage.Spin; Keys(d, "id", "kind", "pid", "why", "odds", "stage"); }
                    else if (stage == "result")
                    {
                        Keys(d, "id", "kind", "pid", "why", "odds", "stage", "dead", "jam", "line");
                        s.Stage = PullStage.Result; s.Dead = Boolean(Required(d, "dead"), "dead");
                        s.Jam = Boolean(Required(d, "jam"), "jam"); s.Line = Text(Required(d, "line"), "line", 1024, true);
                    }
                    else throw Bad("pull stage");
                    break;
                case "deckReveal":
                    if (mode != GameMode.Deck) throw Bad("reveal mode");
                    Keys(d, "id", "kind", "accused", "caller", "cards", "truth", "table", "lied");
                    s.Kind = SceneKind.DeckReveal; s.Accused = Seat(d, "accused"); s.Caller = Seat(d, "caller");
                    s.Cards = Cards(Required(d, "cards"), GameMode.Deck, maxPlayCards); s.Table = Table(Required(d, "table"));
                    s.Lied = Boolean(Required(d, "lied"), "lied"); s.Truth = new List<bool>();
                    var truth = Array(Required(d, "truth"), "truth", maxPlayCards);
                    if (s.Cards.Count == 0 || truth.Count != s.Cards.Count) throw Bad("reveal card/truth count");
                    foreach (var item in truth) s.Truth.Add(Boolean(item, "truth"));
                    break;
                case "showdown":
                    if (mode != GameMode.Poker) throw Bad("showdown mode");
                    Keys(d, "id", "kind", "board", "rows", "winners");
                    s.Kind = SceneKind.Showdown; s.Board = Cards(Required(d, "board"), GameMode.Poker, 5);
                    if (s.Board.Count != 5) throw Bad("showdown board");
                    s.Rows = new List<ShowdownRow>(); s.Winners = new List<int>();
                    var seen = new HashSet<int>();
                    foreach (var item in Array(Required(d, "rows"), "rows", 4))
                    {
                        var row = Object(item, "row"); Keys(row, "pid", "hand", "name", "win");
                        int pid = Seat(row, "pid"); if (!seen.Add(pid)) throw Bad("duplicate showdown seat");
                        var hand = Cards(Required(row, "hand"), GameMode.Poker, 2);
                        if (hand.Count != 2) throw Bad("showdown hand");
                        s.Rows.Add(new ShowdownRow { Pid = pid, Hand = hand, Name = Text(Required(row, "name"), "hand name", 128), Win = Boolean(Required(row, "win"), "win") });
                    }
                    foreach (var item in Array(Required(d, "winners"), "winners", 4))
                    {
                        int pid = Integer(item, "winner", 0, 3);
                        if (!seen.Contains(pid) || s.Winners.Contains(pid)) throw Bad("showdown winner");
                        s.Winners.Add(pid);
                    }
                    if (s.Rows.Count < 2 || s.Winners.Count == 0) throw Bad("showdown participants");
                    foreach (var row in s.Rows) if (row.Win != s.Winners.Contains(row.Pid)) throw Bad("showdown win flags");
                    break;
                default: throw Bad("scene kind");
            }
            return s;
        }

        static List<Card> Cards(object raw, GameMode mode, int maximum)
        {
            var result = new List<Card>();
            foreach (var item in Array(raw, "cards", maximum)) result.Add(ReadCard(item, mode));
            return result;
        }
        static Card Table(object raw) { var card = ReadCard(raw, GameMode.Deck); if (card.IsJoker) throw Bad("table card"); return card; }
        static Card ReadCard(object raw, GameMode mode)
        {
            if (mode == GameMode.Deck)
            {
                switch (Text(raw, "deck card", 1)) { case "K": return Card.King; case "Q": return Card.Queen; case "A": return Card.Ace; case "J": return Card.Joker; default: throw Bad("deck card"); }
            }
            var d = Object(raw, "poker card"); Keys(d, "r", "s");
            return new Card(Integer(Required(d, "r"), "rank", 2, 14), Integer(Required(d, "s"), "suit", 0, 3));
        }
        internal static FormatException Bad(string field) => new FormatException("Invalid " + field + ".");
        internal static object Required(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var value) ? value : throw Bad("missing " + key);
        internal static object Optional(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var value) ? value : null;
        internal static Dictionary<string, object> Object(object value, string field) => value as Dictionary<string, object> ?? throw Bad(field);
        internal static List<object> Array(object value, string field, int maximum)
        { var a = value as List<object>; if (a == null || a.Count > maximum) throw Bad(field); return a; }
        internal static string Text(object value, string field, int maximum, bool nullable = false)
        { if (nullable && value == null) return null; if (!(value is string s) || s.Length > maximum) throw Bad(field); return s; }
        internal static int Integer(object value, string field, int minimum, int maximum)
        { if (!(value is double n) || double.IsNaN(n) || double.IsInfinity(n) || n != Math.Floor(n) || n < minimum || n > maximum) throw Bad(field); return (int)n; }
        internal static bool Boolean(object value, string field) => value is bool b ? b : throw Bad(field);
        static int Seat(Dictionary<string, object> d, string field) => Integer(Required(d, field), field, 0, 3);
        static void Keys(Dictionary<string, object> d, params string[] allowed)
        { foreach (string key in d.Keys) if (System.Array.IndexOf(allowed, key) < 0) throw Bad("unexpected field " + key); }
    }
}
