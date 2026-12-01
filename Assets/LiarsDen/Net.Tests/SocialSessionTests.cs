using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class SocialSessionTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly List<Tuple<int, string>> Sent = new List<Tuple<int, string>>();
            public Action<int, string> Delivered;
            public void Send(int connection, string text) { Sent.Add(Tuple.Create(connection, text)); Delivered?.Invoke(connection, text); }
            public void Close(int connection) { }
            public List<Tuple<int, string>> Social => Sent.FindAll(x => { string op = (string)Raw(x.Item2)["op"]; return op == "chat" || op == "emote"; });
            public string State(int connection) => Sent.FindLast(x => x.Item1 == connection && (string)Raw(x.Item2)["op"] == "state")?.Item2;
        }

        [TestCase("emote")]
        [TestCase("chat")]
        public void HostAuthenticatesSeatAndName_AllowsGhosts_RejectsSpoofedAndSpectatorMessages(string kind)
        {
            var wire = new Wire(); var host = Host(wire, true);
            for (int i = 1; i <= 4; i++) Join(host, i, "p" + i);
            Assert.IsTrue(host.Start(0, new Random(5)));
            host.Game.Players[1].Alive = false;
            string[] before = Snapshots(host.Game); int version = host.Game.Version;
            var local = new List<SocialMessage>(); host.SocialReceived += local.Add; wire.Sent.Clear();
            string key = kind == "emote" ? "id" : "text", value = kind == "emote" ? "panic" : "Still here!";
            host.OnMessage(99, Out(kind, value), 1000);
            host.OnMessage(4, Out(kind, value), 1000);
            host.OnMessage(1, "{\"op\":\"" + kind + "\",\"" + key + "\":\"" + value + "\",\"pid\":0}", 1000);
            host.OnMessage(1, "{\"op\":\"" + kind + "\",\"" + key + "\":\"" + value + "\",\"name\":\"Host\"}", 1000);
            host.OnMessage(1, "{\"op\":\"" + kind + "\",\"" + key + "\":\"" + value + "\",\"n\":1000}", 1000);
            Assert.IsEmpty(local); Assert.IsEmpty(wire.Social);
            host.OnMessage(1, Out(kind, value), 1000);
            Assert.AreEqual(1, local.Count); Assert.AreEqual(1, local[0].Pid); Assert.AreEqual("p1", local[0].Name);
            Assert.AreEqual(value, local[0].Text); Assert.AreEqual(4, wire.Social.Count, "watchers may receive public reactions");
            foreach (var send in wire.Social)
            {
                var raw = Raw(send.Item2); Assert.AreEqual(5, raw.Count); Assert.AreEqual(1d, raw["pid"]);
                Assert.IsFalse(raw.ContainsKey("hand")); Assert.IsFalse(raw.ContainsKey("idx"));
            }
            Assert.AreEqual(version, host.Game.Version); CollectionAssert.AreEqual(before, Snapshots(host.Game));
        }

        [Test]
        public void HostCooldownsAreIndependentAndSurviveReplacement_RejectedMessagesDoNotConsumeThem()
        {
            var wire = new Wire(); var host = Host(wire, true); Join(host, 1, "phone"); host.Start(0, new Random(5));
            var seen = new List<SocialMessage>(); host.SocialReceived += seen.Add;
            host.OnMessage(1, Out("emote", "other"), 1000); host.OnMessage(1, Out("chat", "\n\t"), 1000);
            host.OnMessage(1, Out("emote", "laugh"), 1000); host.OnMessage(1, Out("chat", "Hello"), 1000);
            Join(host, 11, "phone", 1100);
            host.OnMessage(1, Out("emote", "gg"), 10000); // replaced connection cannot act, even after the deadline
            host.OnMessage(11, Out("emote", "gg"), 3499); host.OnMessage(11, Out("chat", "Again"), 2499);
            Assert.AreEqual(2, seen.Count);
            host.OnMessage(11, Out("chat", "Again"), 2500); host.OnMessage(11, Out("emote", "gg"), 3500);
            Assert.AreEqual(4, seen.Count);
            host.BackToLobby(3501); host.OnMessage(11, Out("chat", "Too soon"), 3999);
            host.OnMessage(11, Out("emote", "cheers"), 10000);
            Assert.AreEqual(4, seen.Count, "rematch does not reset chat cooldown and emotes are table-only");
            host.OnMessage(11, Out("chat", "Lobby hello"), 4000);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, seen.Select(x => x.N));
            host.OnDisconnected(11, 4100); host.OnMessage(11, Out("chat", "Disconnected"), 99999);
            Assert.AreEqual(5, seen.Count);
        }

        [Test]
        public void HostLocalSocialUsesActualMatchSeat_AndHandlesClockBoundsWithoutBypassingCooldown()
        {
            var wire = new Wire(); var host = Host(wire, false); Join(host, 1, "phone");
            Assert.IsFalse(host.SendHostChat("hello", 0)); Assert.IsFalse(host.SendHostEmote("laugh", 0));
            host.HostPlays = true; host.HostName = "Dealer";
            Assert.IsTrue(host.SendHostChat("hello", 0)); Assert.IsFalse(host.SendHostChat("again", 1499));
            Assert.IsTrue(host.SendHostChat("again", 1500)); host.Start(1500, new Random(4));
            var seen = new List<SocialMessage>(); host.SocialReceived += seen.Add;
            host.Game.Players[0].Alive = false; host.HostPlays = false; host.HostName = "Changed";
            Assert.IsTrue(host.SendHostEmote("cheers", 1500), "host remains seated even if a lobby setting is changed during play");
            Assert.IsFalse(host.SendHostEmote("laugh", 1499)); Assert.IsFalse(host.SendHostChat("clock reversal", -1));
            Assert.IsTrue(host.SendHostChat("still here", 3000));
            Assert.AreEqual("Dealer", seen[1].Name); Assert.AreEqual(0, seen[1].Pid);
            Assert.IsTrue(host.SendHostEmote("gg", long.MaxValue));
            Assert.IsFalse(host.SendHostEmote("gg", long.MaxValue), "cooldown arithmetic must not overflow");
        }

        [Test]
        public void ChatCleaningBoundsInputPreservesEmojiAndRejectsInvisibleOrOversizePayloads()
        {
            Assert.AreEqual("hello world", SocialMessage.CleanText("  hello\nworld\t "));
            Assert.AreEqual("a b c", SocialMessage.CleanText("a" + (char)0x2028 + "b" + (char)0x2029 + "c"));
            Assert.AreEqual("AB", SocialMessage.CleanText("A\0\u202e\u2066\u200bB"));
            Assert.AreEqual("", SocialMessage.CleanText("\u200b\u200e\ufeff"));
            Assert.AreEqual("", SocialMessage.CleanText(new string('x', 641)));
            Assert.AreEqual(160, SocialMessage.CleanText(new string('x', 640)).Length);
            Assert.AreEqual(new string('a', 158) + "🦝", SocialMessage.CleanText(new string('a', 158) + "🦝extra"));
            string edge = SocialMessage.CleanText(new string('a', 159) + "🦝");
            Assert.AreEqual(159, edge.Length); Assert.IsFalse(char.IsSurrogate(edge[edge.Length - 1]));
            Assert.AreEqual("ab", SocialMessage.CleanText("a\ud800b\udc00"));
            Assert.AreEqual("<3 nice play", SocialMessage.CleanText("<3 nice play"), "presentation escapes plain text rather than interpreting markup");
            var wire = new Wire(); var host = Host(wire, true); Join(host, 1, "phone");
            var seen = new List<SocialMessage>(); host.SocialReceived += seen.Add;
            host.OnMessage(1, Out("chat", new string('x', 641)), 0);
            host.OnMessage(1, Out("chat", new string('x', 640)), 0);
            Assert.AreEqual(1, seen.Count); Assert.AreEqual(160, seen[0].Text.Length);
        }

        [Test]
        public void ClientSocialDedupSurvivesKeepalivesAndRematches_AndResetsOnNewConnection()
        {
            var sent = new List<string>(); var client = Client(sent); var seen = new List<SocialMessage>(); client.SocialReceived += seen.Add;
            client.Receive(Lobby(true));
            Assert.IsTrue(client.Receive(In("chat", "Welcome", 7))); Assert.IsTrue(client.Receive(In("emote", "laugh", 8)));
            client.Receive(Lobby(true)); client.Receive(In("chat", "Welcome", 7)); client.Receive(In("emote", "laugh", 8));
            Assert.AreEqual(2, seen.Count);
            client.SendHello("Phone", "🦝", "phone", "ABCD");
            Assert.IsFalse(client.Receive(In("chat", "Too early", 20)));
            client.Receive(Welcome()); Assert.IsTrue(client.Receive(In("chat", "New room", 1)));
            Assert.AreEqual(3, seen.Count); Assert.AreEqual(1, seen[2].N);
            client.TransportDisconnected(); Assert.IsFalse(client.Receive(In("chat", "Old socket", 21)));
            client.SendHello("Phone", "🦝", "phone", "ABCD"); client.Receive(Welcome()); client.Receive(In("chat", "New session", 1));
            Assert.AreEqual(4, seen.Count);
        }

        [TestCase("pid")]
        [TestCase("sequence")]
        [TestCase("fraction")]
        [TestCase("missingName")]
        [TestCase("extraHand")]
        [TestCase("extraIndex")]
        [TestCase("badId")]
        [TestCase("nameMarkup")]
        [TestCase("chatControls")]
        [TestCase("chatLength")]
        public void ClientRejectsMalformedPublicMessagesAtomically(string fault)
        {
            var client = Client(new List<string>()); int received = 0; client.SocialReceived += _ => received++;
            var data = Raw(In("emote", "laugh", 999));
            switch (fault)
            {
                case "pid": data["pid"] = 4d; break;
                case "sequence": data["n"] = 0d; break;
                case "fraction": data["n"] = 1.5d; break;
                case "missingName": data.Remove("name"); break;
                case "extraHand": data["hand"] = new List<object> { "K" }; break;
                case "extraIndex": data["idx"] = 1d; break;
                case "badId": data["id"] = "__proto__"; break;
                case "nameMarkup": data["name"] = "<b>Host</b>"; break;
                case "chatControls": data["op"] = "chat"; data.Remove("id"); data["text"] = "line\nnext"; break;
                case "chatLength": data["op"] = "chat"; data.Remove("id"); data["text"] = new string('a', 161); break;
            }
            Assert.IsFalse(client.Receive(Json(data))); Assert.AreEqual(0, received);
            Assert.IsTrue(client.Receive(In("chat", "Valid", 1)), "rejected high sequence cannot suppress later valid messages");
            Assert.AreEqual(1, received);
        }

        [Test]
        public void ClientSocialNeverClearsChoiceOrPendingAction_AndSpectatorsCannotSend()
        {
            var sent = new List<string>(); var client = Client(sent); client.Receive(Lobby(false));
            Assert.IsFalse(client.SendChat("Watching")); Assert.IsFalse(client.SendEmote("laugh"));
            client.Receive(Lobby(true)); Assert.IsTrue(client.SendChat("Ready")); Assert.IsFalse(client.SendEmote("laugh"));
            var wire = new Wire(); var host = Host(wire, false); Join(host, 1, "phone"); StartTurn(host, 0);
            client.Receive(wire.State(1)); sent.Clear();
            Assert.IsTrue(client.SendChoice(2)); var view = client.LatestView; int version = client.Version;
            Assert.IsTrue(client.SendEmote("suspect")); client.Receive(In("chat", "Nice cards", 1));
            Assert.AreSame(view, client.LatestView); Assert.AreEqual(version, client.Version);
            Assert.IsTrue(client.SendAction(GameAction.Play(0)));
            Assert.IsTrue(client.ActionPending); client.Receive(In("emote", "laugh", 2));
            Assert.IsTrue(client.SendChat("Your move")); Assert.IsTrue(client.SendEmote("gg"));
            Assert.IsTrue(client.ActionPending);
            Assert.AreEqual("{\"op\":\"choice\",\"count\":0}", sent[2], "social sends never reset local choice intent");
            Assert.IsTrue(sent.FindAll(x => (string)Raw(x)["op"] == "chat" || (string)Raw(x)["op"] == "emote").TrueForAll(x => Raw(x).Count == 2));
        }

        [Test]
        public void ReentrantSocialSendsRetainSequenceOrderAtEveryReceiver()
        {
            var wire = new Wire(); var host = Host(wire, true); Join(host, 1, "one"); Join(host, 2, "two"); host.Start(0, new Random(5));
            bool replied = false; wire.Sent.Clear();
            wire.Delivered = (connection, text) =>
            {
                if (!replied && connection == 1 && (string)Raw(text)["op"] == "emote")
                { replied = true; host.OnMessage(2, Out("chat", "Reply"), 1000); }
            };
            host.OnMessage(1, Out("emote", "cheers"), 1000);
            foreach (int connection in new[] { 1, 2 })
                CollectionAssert.AreEqual(new[] { 1d, 2d }, wire.Social.Where(x => x.Item1 == connection).Select(x => Raw(x.Item2)["n"]));
        }

        [TestCase(GameMode.Deck, 2)]
        [TestCase(GameMode.Poker, 1)]
        public void ChoiceMetadataCoalescesAcrossPushInterval_WithNoCoreChangeOrPrivateCardLeak(GameMode mode, int count)
        {
            var wire = new Wire(); var host = Host(wire, false); host.Mode = mode;
            for (int i = 1; i <= 5; i++) Join(host, i, "p" + i);
            long now = StartTurn(host, 0); string[] before = Snapshots(host.Game); int version = host.Game.Version;
            var client = Client(new List<string>()); client.Receive(wire.State(1));
            wire.Sent.Clear(); host.OnMessage(1, "{\"op\":\"choice\",\"count\":" + count + "}", now + 1);
            host.Tick(now + 1); Assert.IsNull(wire.State(1), "selection push should honor coalescing interval");
            host.Tick(now + host.PushIntervalMs); Assert.IsNotNull(wire.State(1), "selection-only update must remain dirty until sent");
            Assert.AreEqual(version, host.Game.Version); CollectionAssert.AreEqual(before, Snapshots(host.Game));
            foreach (var send in wire.Sent.Where(x => (string)Raw(x.Item2)["op"] == "state"))
            {
                var raw = Raw(send.Item2); CollectionAssert.AreEqual(new[] { (double)count, 0, 0, 0 }, (List<object>)raw["choices"]);
                var view = (Dictionary<string, object>)raw["v"]; Assert.IsFalse(view.ContainsKey("choices"));
                foreach (Dictionary<string, object> player in (List<object>)view["players"]) Assert.IsFalse(player.ContainsKey("hand"));
                if (send.Item1 == 5) Assert.IsFalse(view.ContainsKey("hand"));
                Assert.AreEqual(send.Item1 == 5 ? -1d : send.Item1 - 1d, view["me"]);
            }
            Assert.IsTrue(client.Receive(wire.State(1))); CollectionAssert.AreEqual(new[] { count, 0, 0, 0 }, client.SelectedCardCounts);
            Assert.AreEqual(version, client.LatestView.Version);
            Assert.Throws<NotSupportedException>(() => ((IList<int>)client.SelectedCardCounts)[0] = 0);
        }

        [Test]
        public void LocalChoicesValidateTurnAndMode_AndHostAvatarFreezesWithTheMatch()
        {
            var wire = new Wire(); var host = Host(wire, true); host.HostEmoji = "not a cast member";
            Assert.AreEqual("🦝", host.HostEmoji); host.HostEmoji = "🦊";
            Assert.IsFalse(host.SetLocalChoice(1)); host.Mode = GameMode.Poker; StartTurn(host, 0);
            Assert.AreEqual("🦊", host.Game.Players[0].Emoji); host.HostEmoji = "🐸"; Assert.AreEqual("🦊", host.HostEmoji);
            int version = host.Game.Version;
            Assert.IsFalse(host.SetLocalChoice(2)); Assert.IsFalse(host.SetLocalChoice(-1)); Assert.IsTrue(host.SetLocalChoice(1));
            Assert.AreEqual(1, host.SelectedCardCount(0)); Assert.AreEqual(version, host.Game.Version);
            host.Game.Turn = 1; Assert.IsFalse(host.SetLocalChoice(1)); Assert.IsTrue(host.SetLocalChoice(0));
            Assert.AreEqual(0, host.SelectedCardCount(0)); host.BackToLobby(9000); host.HostEmoji = "🐸"; Assert.AreEqual("🐸", host.HostEmoji);
        }

        [TestCase("[0,0,0]")]
        [TestCase("[0,0,0,0,0]")]
        [TestCase("[-1,0,0,0]")]
        [TestCase("[4,0,0,0]")]
        [TestCase("[0.5,0,0,0]")]
        [TestCase("[\"K\",0,0,0]")]
        [TestCase("null")]
        public void ClientBoundsChoiceMetadataAtomically_AndClearsItOnMissingMetadataLobbyAndDisconnect(string invalid)
        {
            var wire = new Wire(); var host = Host(wire, true); Join(host, 1, "phone"); long now = StartTurn(host, 0);
            host.SetLocalChoice(2); host.Tick(now + 100);
            var client = Client(new List<string>()); string valid = wire.State(1); Assert.IsTrue(client.Receive(valid));
            var view = client.LatestView; var raw = Raw(valid); raw["choices"] = JsonReader.Parse(invalid);
            Assert.IsFalse(client.Receive(Json(raw))); Assert.AreSame(view, client.LatestView);
            CollectionAssert.AreEqual(new[] { 2, 0, 0, 0 }, client.SelectedCardCounts);
            raw.Remove("choices"); Assert.IsTrue(client.Receive(Json(raw))); CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, client.SelectedCardCounts);
            client.Receive(valid); client.Receive(Lobby(true)); CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, client.SelectedCardCounts);
            client.Receive(valid); client.TransportDisconnected(); CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, client.SelectedCardCounts);
        }

        static HostSession Host(Wire wire, bool plays) => new HostSession(wire, new Random(11), "ABCD") { HostPlays = plays, HostName = "Host" };
        static void Join(HostSession host, int connection, string id, long now = 0)
            => host.OnMessage(connection, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", "ABCD").Prop("name", id)
                .Prop("emoji", "🦝").Prop("id", id).EndObject().ToString(), now);
        static long StartTurn(HostSession host, int starter)
        {
            Assert.IsTrue(host.Start(0, new Random(7))); host.Game.Wait.Starter = starter;
            long now = host.Game.Wait.At; host.Tick(now); Assert.AreEqual(Phase.Turn, host.Game.Phase); Assert.AreEqual(starter, host.Game.Turn); return now;
        }
        static ClientSession Client(List<string> sent)
        { var client = new ClientSession(sent.Add); client.SendHello("Phone", "🦝", "phone", "ABCD"); client.Receive(Welcome()); return client; }
        static string Welcome() => "{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":1}";
        static string Lobby(bool seated) => "{\"op\":\"lobby\",\"code\":\"ABCD\",\"mode\":\"deck\",\"names\":[\"Host\",\"Phone\"],\"seated\":" + (seated ? "true" : "false") + ",\"waiting\":0}";
        static string Out(string kind, string value) => new JsonWriter().BeginObject().Prop("op", kind).Prop(kind == "emote" ? "id" : "text", value).EndObject().ToString();
        static string In(string kind, string value, int sequence) => new JsonWriter().BeginObject().Prop("op", kind).Prop("pid", 0).Prop("name", "Host")
            .Prop("n", sequence).Prop(kind == "emote" ? "id" : "text", value).EndObject().ToString();
        static string[] Snapshots(Game game) => Enumerable.Range(-1, 5).Select(seat => Protocol.ViewJson(GameEngine.View(game, seat))).ToArray();
        static Dictionary<string, object> Raw(string json) => (Dictionary<string, object>)JsonReader.Parse(json);
        static string Json(object value)
        {
            if (value == null) return "null";
            if (value is Dictionary<string, object> obj)
                return "{" + string.Join(",", obj.Select(pair => new JsonWriter().Value(pair.Key).ToString() + ":" + Json(pair.Value))) + "}";
            if (value is List<object> array) return "[" + string.Join(",", array.Select(Json)) + "]";
            if (value is string text) return new JsonWriter().Value(text).ToString();
            if (value is bool flag) return flag ? "true" : "false";
            return ((double)value).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
