using System;
using System.Collections.Generic;
using LiarsDen.Core;

namespace LiarsDen.Net
{
    /// <summary>
    /// Wire format between the host and phone/PC clients. Views are written in exactly the shape
    /// reference/web-prototype/public/engine.js <c>E.view()</c> produces, so the prototype's <c>ui.js</c>
    /// renders them unchanged:
    /// cards are 'K' 'Q' 'A' 'J' (Liar's Deck) or {r, s} (poker); fx is {name, n}; bubbles is {pid: {t, n}};
    /// phase/mode/scene kinds/stages are the JS strings.
    ///
    /// Messages, phone → host: {op:'hello', code, name, emoji, id} · {op:'act', a:{type, idx}}.
    /// Host → phone: {op:'welcome', code, you} · {op:'reject'|'replaced', reason} · {op:'lobby', ...} · {op:'state', role, v} · {op:'err', e}.
    /// </summary>
    public static class Protocol
    {
        // ---------- views ----------

        public static string ViewJson(GameView v)
        {
            var w = new JsonWriter();
            WriteView(w, v);
            return w.ToString();
        }

        public static void WriteView(JsonWriter w, GameView v)
        {
            w.BeginObject();
            w.Prop("mode", ModeName(v.Mode));
            w.Prop("v", v.Version);
            w.Prop("turn", v.Turn);
            w.Prop("phase", PhaseName(v.Phase));
            w.Prop("msg", v.Message);
            w.Prop("house", v.House);

            w.Name("bubbles").BeginObject();
            if (v.Bubbles != null)
                for (int i = 0; i < v.Bubbles.Length; i++)
                {
                    var b = v.Bubbles[i];
                    if (b == null) continue;
                    w.Name(i.ToString()).BeginObject().Prop("t", b.Text).Prop("n", b.N).EndObject();
                }
            w.EndObject();

            w.Name("fx");
            if (v.Fx == null) w.Null();
            else w.BeginObject().Prop("name", FxName(v.Fx.Kind)).Prop("n", v.Fx.N).EndObject();

            w.Prop("over", v.Over);
            w.Name("result");
            if (v.Result == null) w.Null();
            else w.BeginObject().Prop("winner", v.Result.Winner).Prop("name", v.Result.Name).Prop("emoji", v.Result.Emoji).EndObject();

            w.Prop("me", v.Me);
            w.Name("scene");
            WriteScene(w, v.Scene);

            w.Name("players").BeginArray();
            bool poker = v.Mode == GameMode.Poker && v.Poker != null;
            foreach (var p in v.Players)
            {
                w.BeginObject()
                    .Prop("pid", p.Pid).Prop("name", p.Name).Prop("emoji", p.Emoji)
                    .Prop("human", p.Human).Prop("alive", p.Alive).Prop("cards", p.Cards).Prop("shots", p.Shots);
                if (!p.Participating) w.Prop("participating", false);
                if (poker) w.Prop("bet", p.Bet).Prop("folded", p.Folded).Prop("coward", p.Coward).Prop("allin", p.AllIn);
                w.EndObject();
            }
            w.EndArray();

            if (v.Mode == GameMode.Deck && v.Deck != null)
            {
                w.Name("deck").BeginObject().Name("table");
                WriteCard(w, v.Deck.Table);
                var mix = v.Deck.Composition;
                w.Prop("maxPlayCards", v.Deck.MaxPlayCards);
                w.Prop("finalClaim", v.Deck.FinalClaim);
                w.Prop("roundWinner", v.Deck.RoundWinner);
                w.Name("composition").BeginObject().Prop("K", mix.Kings).Prop("Q", mix.Queens)
                    .Prop("A", mix.Aces).Prop("J", mix.Jokers).EndObject();
                w.Prop("pile", v.Deck.Pile).Name("last");
                if (v.Deck.Last == null) w.Null();
                else w.BeginObject().Prop("pid", v.Deck.Last.Pid).Prop("n", v.Deck.Last.N).EndObject();
                w.EndObject();
            }
            if (poker)
            {
                w.Name("poker").BeginObject().Prop("stage", v.Poker.Stage).Name("board");
                WriteCards(w, v.Poker.Board);
                w.Prop("allin", v.Poker.AllIn).Prop("pot", v.Poker.Pot).EndObject();
            }

            // Only a seated viewer gets a hand (their own). Spectators/TV get none of these fields.
            if (v.Hand != null)
            {
                w.Name("hand");
                WriteCards(w, v.Hand);
                w.Prop("cowardUsed", v.CowardUsed).Prop("switched", v.Switched).Prop("myTurn", v.MyTurn);
            }
            w.EndObject();
        }

        public static void WriteScores(JsonWriter w, IReadOnlyList<ScoreEntry> scores)
        {
            w.Name("scores").BeginArray();
            if (scores != null)
                for (int i = 0; i < scores.Count && i < SessionScores.MaxPublicRows; i++)
                {
                    var s = scores[i];
                    w.BeginObject().Prop("id", s.Id).Prop("name", s.Name).Prop("emoji", s.Emoji)
                        .Prop("wins", s.Wins).Prop("human", s.Human).Prop("points", s.Points);
                    // Awards are short public titles ("Eagle Eye ×3"); omitted when the row holds none.
                    if (s.Awards != null && s.Awards.Count > 0)
                    {
                        w.Name("awards").BeginArray();
                        for (int a = 0; a < s.Awards.Count && a < SessionScores.MaxAwardsPerRow; a++) w.Value(s.Awards[a]);
                        w.EndArray();
                    }
                    w.EndObject();
                }
            w.EndArray();
        }

        static void WriteScene(JsonWriter w, Scene s)
        {
            if (s == null) { w.Null(); return; }
            w.BeginObject().Prop("id", s.Id);
            switch (s.Kind)
            {
                case SceneKind.DeckReveal:
                    w.Prop("kind", "deckReveal").Prop("accused", s.Accused).Prop("caller", s.Caller).Name("cards");
                    WriteCards(w, s.Cards);
                    w.Name("truth").BeginArray();
                    foreach (bool t in s.Truth) w.Value(t);
                    w.EndArray();
                    w.Name("table");
                    WriteCard(w, s.Table);
                    w.Prop("lied", s.Lied);
                    break;
                case SceneKind.Showdown:
                    w.Prop("kind", "showdown").Name("board");
                    WriteCards(w, s.Board);
                    w.Name("rows").BeginArray();
                    foreach (var r in s.Rows)
                    {
                        w.BeginObject().Prop("pid", r.Pid).Name("hand");
                        WriteCards(w, r.Hand);
                        w.Prop("name", r.Name).Prop("win", r.Win).EndObject();
                    }
                    w.EndArray();
                    w.Name("winners").BeginArray();
                    foreach (int id in s.Winners) w.Value(id);
                    w.EndArray();
                    break;
                case SceneKind.Pull:
                    w.Prop("kind", "pull").Prop("pid", s.Pid).Prop("why", s.Why).Prop("odds", s.Odds)
                        .Prop("stage", s.Stage == PullStage.Spin ? "spin" : "result");
                    // The outcome only exists on the wire once it's revealed.
                    if (s.Stage == PullStage.Result) w.Prop("dead", s.Dead).Prop("jam", s.Jam).Prop("line", s.Line);
                    break;
            }
            w.EndObject();
        }

        static void WriteCards(JsonWriter w, List<Card> cards)
        {
            w.BeginArray();
            if (cards != null) foreach (var c in cards) WriteCard(w, c);
            w.EndArray();
        }

        /// <summary>Liar's Deck card → "K"/"Q"/"A"/"J"; poker card → {"r":rank,"s":suit}.</summary>
        public static void WriteCard(JsonWriter w, Card c)
        {
            if (c.IsDeckCard) w.Value(c.Code);
            else w.BeginObject().Prop("r", c.Rank).Prop("s", c.Suit).EndObject();
        }

        public static string ModeName(GameMode m) => m == GameMode.Deck ? "deck" : "poker";

        public static string PhaseName(Phase p) => p == Phase.Turn ? "turn" : p == Phase.Over ? "over" : "busy";

        public static string FxName(FxKind k) => k.ToString().ToLowerInvariant();

        // Cosmetic intent carries a count only. Extra fields are rejected so private selections
        // cannot accidentally become part of the public character-pose protocol.
        public static bool TryParseChoice(Dictionary<string, object> message, out int count)
        {
            count = 0;
            if (message == null || message.Count != 2 || !message.TryGetValue("op", out var op) ||
                !(op is string name) || name != "choice" || !message.TryGetValue("count", out var value) ||
                !(value is double n) || double.IsNaN(n) || double.IsInfinity(n) || n != Math.Floor(n) || n < 0 || n > 5)
                return false;
            count = (int)n;
            return true;
        }

        // ---------- actions ----------

        static readonly Dictionary<string, ActionType> ActionTypes = new Dictionary<string, ActionType>
        {
            { "play", ActionType.Play }, { "liar", ActionType.Liar }, { "call", ActionType.Call }, { "fold", ActionType.Fold },
            { "coward", ActionType.Coward }, { "allin", ActionType.AllIn }, { "match", ActionType.Match }, { "switch", ActionType.Switch }, { "accept", ActionType.Accept },
        };

        /// <summary>
        /// Turn a client's <c>{type, idx}</c> into a <see cref="GameAction"/>. Anything malformed becomes an action
        /// the engine rejects with "Bad action." (never an exception): the engine is fuzz-tested against garbage.
        /// </summary>
        public static GameAction ParseAction(object raw)
        {
            var bad = new GameAction { Type = (ActionType)(-1) };
            if (!(raw is Dictionary<string, object> d)) return bad;
            if (!d.TryGetValue("type", out var t) || !(t is string ts) || !ActionTypes.TryGetValue(ts, out var type)) return bad;
            var a = new GameAction { Type = type };
            d.TryGetValue("idx", out var idx);
            if (type == ActionType.Play)
            {
                if (idx is List<object> list)
                {
                    var ints = new List<int>();
                    foreach (var o in list)
                    {
                        if (!(o is double n) || n != Math.Floor(n) || n < -1000 || n > 1000) return bad;
                        ints.Add((int)n);
                    }
                    a.Indices = ints.ToArray();
                }
            }
            else if (type == ActionType.Switch)
            {
                a.Index = idx is double n && n == Math.Floor(n) && n >= -1000 && n <= 1000 ? (int)n : -1;
            }
            return a;
        }

        public static string ActionJson(GameAction a)
        {
            var w = new JsonWriter().BeginObject();
            string type = null;
            foreach (var kv in ActionTypes) if (kv.Value == a.Type) type = kv.Key;
            w.Prop("type", type);
            if (a.Type == ActionType.Play && a.Indices != null)
            {
                w.Name("idx").BeginArray();
                foreach (int i in a.Indices) w.Value(i);
                w.EndArray();
            }
            if (a.Type == ActionType.Switch) w.Prop("idx", a.Index);
            return w.EndObject().ToString();
        }

        // ---------- input cleaning (same rules as the prototype's app.js) ----------

        public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ";

        public static string MakeCode(Random rng)
        {
            var c = new char[4];
            for (int i = 0; i < 4; i++) c[i] = CodeAlphabet[rng.Next(CodeAlphabet.Length)];
            return new string(c);
        }

        /// <summary>Upper-case letters only, first 4.</summary>
        public static string CleanCode(object raw)
        {
            if (!(raw is string s)) return "";
            var chars = new List<char>(4);
            foreach (char ch in s.ToUpperInvariant())
                if (ch >= 'A' && ch <= 'Z' && chars.Count < 4) chars.Add(ch);
            return new string(chars.ToArray());
        }

        /// <summary>No control characters or angle brackets, trimmed, max 12 UTF-16 units, default "Sinner".</summary>
        public static string CleanName(object raw)
        {
            var s = raw as string ?? "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char ch in s)
                if (ch >= 0x20 && ch != 0x7f && ch != '<' && ch != '>') sb.Append(ch);
            var t = sb.ToString().Trim();
            if (t.Length > 12) t = t.Substring(0, 12);
            if (t.Length > 0 && char.IsHighSurrogate(t[t.Length - 1])) t = t.Substring(0, t.Length - 1);
            t = t.Trim();
            return t.Length > 0 ? t : "Sinner";
        }

        public static string CleanEmoji(object raw)
        {
            var s = raw as string;
            return s != null && Array.IndexOf(Content.Avatars, s) >= 0 ? s : "🦝";
        }
    }
}
