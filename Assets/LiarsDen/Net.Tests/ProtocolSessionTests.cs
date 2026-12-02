using System;
using System.Collections.Generic;
using System.Globalization;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public class ProtocolSessionTests
    {
        [Test]
        public void Json_RoundTripsNestedDataAndEscapes()
        {
            string text = "quote\" slash\\ line\n tab\t \b\f\r " + (char)0 + (char)0x2028 + (char)0x2029 + " 🦝";
            var writer = new JsonWriter().BeginObject().Prop("name", text).Name("items").BeginArray()
                .Value(-123).Value(1234567890123L).Value(true).Null().BeginObject().Prop("empty", "").EndObject()
                .BeginArray().EndArray().EndArray().EndObject();
            string json = writer.ToString();
            StringAssert.Contains("\\u0000\\u2028\\u2029", json);
            StringAssert.Contains("\\\"", json);
            var value = Obj(JsonReader.Parse(json));
            Assert.AreEqual(text, value["name"]);
            var items = Arr(value["items"]);
            Assert.AreEqual(-123d, items[0]);
            Assert.AreEqual(1234567890123d, items[1]);
            Assert.AreEqual(true, items[2]);
            Assert.IsNull(items[3]);
            Assert.AreEqual("", Obj(items[4])["empty"]);
            Assert.IsEmpty(Arr(items[5]));
            Assert.AreEqual("A🦝", JsonReader.Parse("\"\\u0041\\ud83e\\udd9d\""));
        }

        [TestCase("01")]
        [TestCase("-01")]
        [TestCase("1.")]
        [TestCase("1e")]
        [TestCase("1e+")]
        [TestCase("1e9999")]
        [TestCase("[1,]")]
        [TestCase("{\"a\":true,}")]
        [TestCase("{\"a\":\"raw\nnewline\"}")]
        [TestCase("{\"a\":\"\\uZZZZ\"}")]
        [TestCase("{\"a\":\"\\u 041\"}")]
        [TestCase("{\"a\":false} trailing")]
        [TestCase("tru")]
        [TestCase("")]
        public void Json_RejectsMalformedInput(string json)
        {
            Assert.Throws<FormatException>(() => JsonReader.Parse(json));
            Assert.IsNull(JsonReader.TryParseObject(json));
        }

        [Test]
        public void Json_UsesInvariantNumbersAndBoundsNesting()
        {
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                Assert.AreEqual(-125d, JsonReader.Parse("-1.25e+2"));
                Assert.AreEqual("[12,-3]", new JsonWriter().BeginArray().Value(12).Value(-3).EndArray().ToString());
            }
            finally { CultureInfo.CurrentCulture = before; }
            Assert.Throws<FormatException>(() => JsonReader.Parse(new string('[', 100) + "0" + new string(']', 100)));
            Assert.IsNull(JsonReader.TryParseObject(null));
            Assert.IsNull(JsonReader.TryParseObject("[]"));
        }

        [Test]
        public void Actions_RoundTripAndRejectMixedInvalidIndices()
        {
            var actions = new[] { GameAction.Play(0, 2), GameAction.Liar(), GameAction.Call(), GameAction.Fold(),
                GameAction.Coward(), GameAction.AllIn(), GameAction.Match(), GameAction.Switch(1), GameAction.Accept() };
            foreach (var expected in actions)
            {
                var actual = Protocol.ParseAction(JsonReader.Parse(Protocol.ActionJson(expected)));
                Assert.AreEqual(expected.Type, actual.Type);
                if (expected.Type == ActionType.Play) CollectionAssert.AreEqual(expected.Indices, actual.Indices);
                if (expected.Type == ActionType.Switch) Assert.AreEqual(expected.Index, actual.Index);
            }
            foreach (string json in new[] { "null", "[]", "{}", "{\"type\":\"cheat\"}",
                "{\"type\":\"play\",\"idx\":[0,\"1\"]}", "{\"type\":\"play\",\"idx\":[0,0.5]}" })
                Assert.AreEqual((ActionType)(-1), Protocol.ParseAction(JsonReader.Parse(json)).Type, json);
            Assert.AreEqual(-1, Protocol.ParseAction(JsonReader.Parse("{\"type\":\"switch\",\"idx\":\"0\"}")).Index);
        }

        [Test]
        public void InputCleaning_BoundsNamesAndPreservesValidEmoji()
        {
            Assert.AreEqual("ABCD", Protocol.CleanCode(" a1b c-d e"));
            Assert.AreEqual("Sinner", Protocol.CleanName("<>\n\t"));
            Assert.AreEqual("abcdefghijk", Protocol.CleanName("abcdefghijk🦝"));
            Assert.AreEqual("🦝", Protocol.CleanEmoji("<img>"));
            Assert.AreEqual("🦊", Protocol.CleanEmoji("🦊"));
            var rng = new Random(9);
            for (int i = 0; i < 100; i++)
            {
                string code = Protocol.MakeCode(rng);
                Assert.AreEqual(4, code.Length);
                foreach (char c in code) StringAssert.Contains(c.ToString(), Protocol.CodeAlphabet);
            }
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void ViewJson_MatchesPhoneContractAndPrivacyThroughoutGames(GameMode mode)
        {
            var kinds = new HashSet<SceneKind>();
            var stages = new HashSet<PullStage>();
            for (int seed = 1; seed <= 8; seed++)
            {
                var humans = new List<HumanSeat>();
                for (int i = 0; i < 4; i++) humans.Add(new HumanSeat("P" + i, "🦝", "secret-key-" + i));
                var game = GameEngine.Create(mode, humans, 0, new Random(seed));
                var rng = new Random(seed * 51);
                long now = 0;
                for (int step = 0; step < 3000; step++)
                {
                    for (int seat = -1; seat < 4; seat++) CheckView(game, seat, Obj(JsonReader.Parse(Protocol.ViewJson(GameEngine.View(game, seat)))));
                    if (game.Scene != null)
                    {
                        kinds.Add(game.Scene.Kind);
                        if (game.Scene.Kind == SceneKind.Pull) stages.Add(game.Scene.Stage);
                    }
                    if (game.Over) break;
                    if (game.Phase == Phase.Turn)
                    {
                        int seat = game.Turn;
                        GameAction action;
                        if (mode == GameMode.Deck)
                            action = game.Players[seat].Hand.Count == 0 || (game.Deck.Last != null && rng.Next(3) == 0)
                                ? GameAction.Liar() : GameAction.Play(0);
                        else action = game.Poker.AllIn >= 0 ? GameAction.Match()
                            : rng.Next(8) == 0 ? GameAction.AllIn() : GameAction.Call();
                        Assert.IsNull(GameEngine.Act(game, seat, action, now));
                    }
                    else
                    {
                        Assert.IsNotNull(game.Wait, "busy game must have a scheduled continuation");
                        now = Math.Max(now + 1, game.Wait.At);
                        GameEngine.Tick(game, now);
                    }
                }
                Assert.IsTrue(game.Over, "simulation stalled for seed " + seed);
            }
            Assert.That(kinds, Does.Contain(mode == GameMode.Deck ? SceneKind.DeckReveal : SceneKind.Showdown));
            Assert.That(kinds, Does.Contain(SceneKind.Pull));
            Assert.That(stages, Does.Contain(PullStage.Spin));
            Assert.That(stages, Does.Contain(PullStage.Result));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Session_SeatsInJoinOrderAndSendsPrivateViews(bool hostPlays)
        {
            var wire = new FakeTransport();
            var session = Room(wire, hostPlays);
            for (int c = 1; c <= 5; c++) Join(session, c);
            session.Tick(0);
            var lobby = wire.Last(5, "lobby");
            Assert.AreEqual(false, lobby["seated"]);
            Assert.AreEqual(hostPlays ? 2d : 1d, lobby["waiting"]);
            Assert.AreEqual(4, Arr(lobby["names"]).Count);
            Assert.IsTrue(session.Start(0, new Random(5)));
            Assert.IsFalse(session.Start(0));
            session.Tick(session.Game.Wait.At);
            Assert.AreEqual(hostPlays ? 0 : -1, session.HostSeat);
            for (int c = 1; c <= 5; c++)
            {
                var state = wire.Last(c, "state");
                int seat = c <= (hostPlays ? 3 : 4) ? c - (hostPlays ? 0 : 1) : -1;
                Assert.AreEqual(seat, session.Peers[c - 1].Seat);
                Assert.AreEqual(seat < 0 ? "watch" : "player", state["role"]);
                CheckView(session.Game, seat, Obj(state["v"]));
            }
        }

        [Test]
        public void Session_RejectsWrongCodeAndUnauthenticatedActions()
        {
            var wire = new FakeTransport();
            var session = Room(wire);
            Join(session, 1, code: "WRNG");
            Assert.AreEqual(0, session.Peers.Count);
            Assert.IsNotNull(wire.Last(1, "reject")["reason"]);
            Assert.That(wire.Closed, Does.Contain(1));
            session.OnMessage(9, "{\"op\":\"act\",\"a\":{\"type\":\"play\",\"idx\":[0]}}", 0);
            Assert.IsFalse(session.Start(0));
            Assert.IsNull(session.Game);
            Join(session, 2);
            Assert.IsTrue(session.Start(0));
            int version = session.Game.Version;
            session.OnMessage(9, "{\"op\":\"act\",\"a\":{\"type\":\"liar\"}}", 0);
            Assert.AreEqual(version, session.Game.Version);
        }

        [TestCase(GameMode.Deck)]
        [TestCase(GameMode.Poker)]
        public void Session_PhoneActionsUpdateHostAndSpectatorsCannotAct(GameMode mode)
        {
            var wire = new FakeTransport();
            var session = Room(wire);
            session.Mode = mode;
            for (int c = 1; c <= 5; c++) Join(session, c);
            session.Start(0, new Random(12));
            long now = session.Game.Wait.At;
            session.Tick(now);
            int seat = session.Game.Turn;
            int before = session.Game.Version;
            var action = mode == GameMode.Deck ? GameAction.Play(0) : GameAction.Call();
            SendAction(session, 5, action, now);
            Assert.AreEqual(before, session.Game.Version);
            StringAssert.Contains("watching", (string)wire.Last(5, "err")["e"]);
            SendAction(session, (seat + 1) % 4 + 1, action, now);
            Assert.AreEqual(before, session.Game.Version, "another player cannot act for the current seat");
            SendAction(session, seat + 1, action, now);
            Assert.Greater(session.Game.Version, before);
            Assert.IsTrue(session.Tick(now + 100), "the host must redraw a phone action even without a scheduled engine step");
            CheckView(session.Game, seat, Obj(wire.Last(seat + 1, "state")["v"]));
            Assert.IsNotNull(session.ActLocal(action, now), "TV mode has no local seat");
        }

        [Test]
        public void Session_ReconnectWithinGraceKeepsSeatAndIgnoresOldSocket()
        {
            var wire = new FakeTransport();
            var session = Room(wire, true);
            Join(session, 1, id: "phone");
            session.Start(0);
            session.OnDisconnected(1, 100);
            session.Tick(10099);
            Assert.IsTrue(session.Game.Players[1].Human);
            Join(session, 2, 10099, id: "phone");
            Assert.AreEqual(1, session.Peers.Count);
            Assert.AreEqual(1, session.Peers[0].Seat);
            Assert.AreEqual(1d, Obj(wire.Last(2, "state")["v"])["me"]);
            session.OnDisconnected(1, 10100);
            session.Tick(30000);
            Assert.IsTrue(session.Peers[0].Connected);
            Assert.IsTrue(session.Game.Players[1].Human);
            // A reload can open its replacement socket before the browser closes the previous one.
            Join(session, 3, 30001, id: "phone");
            Assert.That(wire.Closed, Does.Contain(2));
            session.OnDisconnected(2, 30002);
            Assert.IsTrue(session.Peers[0].Connected);
            Assert.AreEqual(3, session.Peers[0].Connection);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Session_AfterGraceBotTakesSeatAndLateReconnectWatches(bool tickBeforeHello)
        {
            var wire = new FakeTransport();
            var session = Room(wire, true);
            Join(session, 1, id: "phone");
            session.Start(0);
            session.OnDisconnected(1, 100);
            if (tickBeforeHello) session.Tick(10100);
            Join(session, 2, 10100, id: "phone");
            Assert.IsFalse(session.Game.Players[1].Human);
            StringAssert.EndsWith("🤖", session.Game.Players[1].Name);
            Assert.AreEqual(-1, session.Peers[0].Seat);
            Assert.AreEqual("watch", wire.Last(2, "state")["role"]);
            Assert.IsFalse(Obj(wire.Last(2, "state")["v"]).ContainsKey("hand"));
        }

        [Test]
        public void Session_ReplacementTellsOldTabToStopRetryingBeforeClosing()
        {
            var wire = new FakeTransport();
            var session = Room(wire, true);
            Join(session, 1, id: "shared-tab-id");
            session.Start(0);
            wire.Events.Clear();
            Join(session, 2, 1, id: "shared-tab-id");
            CollectionAssert.AreEqual(new[] { "send:1:replaced", "close:1", "send:2:welcome", "send:2:state" }, wire.Events);
            StringAssert.Contains("another tab", (string)wire.Last(1, "replaced")["reason"]);
            Assert.AreEqual(1, session.Peers.Count);
            Assert.AreEqual(1, session.Peers[0].Seat);
            Assert.AreEqual(2, session.Peers[0].Connection);
            session.OnDisconnected(1, 2);
            Assert.IsTrue(session.Peers[0].Connected);
        }

        [Test]
        public void Session_StartRequiresConnectedHumanAndPrunesExpiredLobbySeats()
        {
            var wire = new FakeTransport();
            var session = Room(wire);
            Assert.IsFalse(session.CanStart);
            Join(session, 1);
            session.OnDisconnected(1, 0);
            Assert.IsFalse(session.CanStart);
            Assert.IsFalse(session.Start(1));
            Join(session, 2, 10001);
            Assert.AreEqual(1, session.Peers.Count);
            Assert.IsTrue(session.CanStart);
            session.Start(10001);
            Assert.AreEqual("Phone2", session.Game.Players[0].Name);
        }

        [Test]
        public void Session_BackToLobbyKeepsConnectedPhonesAndCanSwitchMode()
        {
            var wire = new FakeTransport();
            var session = Room(wire, true);
            Join(session, 1);
            Join(session, 2);
            session.Start(0);
            session.OnDisconnected(2, 1);
            session.BackToLobby(2);
            Assert.IsFalse(session.InGame);
            Assert.AreEqual(-1, session.HostSeat);
            Assert.AreEqual(1, session.Peers.Count);
            Assert.AreEqual(-1, session.Peers[0].Seat);
            Assert.AreEqual("lobby", wire.Last(1, "lobby")["op"]);
            session.HostPlays = false;
            session.Mode = GameMode.Poker;
            Assert.IsTrue(session.Start(3));
            Assert.AreEqual(GameMode.Poker, session.Game.Mode);
            Assert.AreEqual(0, session.Peers[0].Seat);
            Assert.AreEqual(-1, session.HostSeat);
        }

        [TestCase(GameMode.Deck, 3)]
        [TestCase(GameMode.Poker, 1)]
        public void Selection_CountOnlyIsHostLocalAndBoundedToCurrentSeat(GameMode mode, int maximum)
        {
            var wire = new FakeTransport(); var room = Room(wire); room.Mode = mode;
            for (int c = 1; c <= 5; c++) Join(room, c);
            room.Start(0, new Random(12)); long now = room.Game.Wait.At; room.Tick(now);
            int seat = room.Game.Turn, version = room.Game.Version, frames = wire.Events.Count;
            string choice = "{\"op\":\"choice\",\"count\":" + maximum + "}";
            room.OnMessage(5, choice, now); room.OnMessage(999, choice, now);
            room.OnMessage((seat + 1) % 4 + 1, choice, now);
            Assert.AreEqual(0, room.SelectedCardCount(seat));
            room.OnMessage(seat + 1, choice, now);
            Assert.AreEqual(maximum, room.SelectedCardCount(seat));
            Assert.AreEqual(version, room.Game.Version, "cosmetics cannot mutate the game");
            Assert.AreEqual(frames, wire.Events.Count, "selection is not sent to phones or spectators");
            Assert.IsTrue(room.Tick(now + 1), "host presentation notices cosmetic changes");
            room.OnMessage(seat + 1, "{\"op\":\"choice\",\"count\":" + (maximum + 1) + "}", now);
            Assert.AreEqual(maximum, room.SelectedCardCount(seat));
            Assert.Throws<NotSupportedException>(() => ((IList<int>)room.SelectedCardCounts)[seat] = 2);
            room.Game.Players[seat].Hand.RemoveRange(1, room.Game.Players[seat].Hand.Count - 1);
            room.OnMessage(seat + 1, "{\"op\":\"choice\",\"count\":2}", now);
            Assert.AreEqual(0, room.SelectedCardCount(seat), "cannot select more than the remaining hand");
        }

        [TestCase("{\"op\":\"choice\",\"count\":-1}")]
        [TestCase("{\"op\":\"choice\",\"count\":1.5}")]
        [TestCase("{\"op\":\"choice\",\"count\":\"1\"}")]
        [TestCase("{\"op\":\"choice\",\"count\":true}")]
        [TestCase("{\"op\":\"choice\",\"count\":6}")]
        [TestCase("{\"op\":\"choice\",\"count\":1,\"idx\":[0]}")]
        [TestCase("{\"op\":\"choice\",\"count\":1,\"rank\":\"K\"}")]
        [TestCase("{\"op\":\"choice\"}")]
        public void Selection_RejectsMalformedOrPrivatePayloads(string message)
        {
            Assert.IsFalse(Protocol.TryParseChoice(JsonReader.TryParseObject(message), out _));
        }

        [Test]
        public void Selection_ResetsOnTurnPhaseHandDisconnectReplacementAndRematch()
        {
            var room = Room(new FakeTransport());
            for (int c = 1; c <= 4; c++) Join(room, c);
            room.Start(0, new Random(12)); long now = room.Game.Wait.At; room.Tick(now);
            int seat = room.Game.Turn, connection = seat + 1;
            Action choose = () => room.OnMessage(connection, "{\"op\":\"choice\",\"count\":1}", now);
            choose(); Assert.AreEqual(1, room.SelectedCardCount(seat));
            room.Game.Phase = Phase.Busy; Assert.AreEqual(0, room.SelectedCardCount(seat));
            room.Game.Phase = Phase.Turn; choose();
            room.Game.Turn = (seat + 1) % 4; Assert.AreEqual(0, room.SelectedCardCount(seat));
            room.Game.Turn = seat; choose();
            var hand = room.Game.Players[seat].Hand;
            hand[0] = hand[0] == Card.King ? Card.Queen : Card.King;
            Assert.AreEqual(0, room.SelectedCardCount(seat), "same-sized changed hands clear intent");
            choose(); room.OnDisconnected(connection, now); Assert.AreEqual(0, room.SelectedCardCount(seat));
            Join(room, 20, now + 1, id: "device-" + connection); connection = 20; choose();
            Assert.AreEqual(1, room.SelectedCardCount(seat));
            Join(room, 21, now + 2, id: "device-" + (seat + 1)); connection = 21;
            Assert.AreEqual(0, room.SelectedCardCount(seat));
            choose(); room.BackToLobby(now + 3);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, room.SelectedCardCounts);
            Assert.IsTrue(room.Start(now + 4)); choose();
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0 }, room.SelectedCardCounts);
        }

        [Test]
        public void Selection_PokerSwitchEligibilityAndSameTurnActionClearIntent()
        {
            var room = Room(new FakeTransport()); room.Mode = GameMode.Poker;
            for (int c = 1; c <= 4; c++) Join(room, c);
            room.Start(0, new Random(12)); long now = room.Game.Wait.At; room.Tick(now);
            int seat = room.Game.Turn;
            room.OnMessage(seat + 1, "{\"op\":\"choice\",\"count\":1}", now);
            Assert.AreEqual(1, room.SelectedCardCount(seat));
            SendAction(room, seat + 1, GameAction.Switch(0), now);
            Assert.AreEqual(0, room.SelectedCardCount(seat));
            room.OnMessage(seat + 1, "{\"op\":\"choice\",\"count\":1}", now);
            Assert.AreEqual(0, room.SelectedCardCount(seat), "used switch cannot raise another card");
        }

        // Keys are fixed to the prototype shape plus explicit public Deck-option fields, never inferred from the serializer.
        static void CheckView(Game game, int seat, Dictionary<string, object> view)
        {
            var keys = new List<string> { "mode", "v", "turn", "phase", "msg", "house", "bubbles", "fx", "over", "result", "me", "scene", "players" };
            if (game.Deck != null) keys.Add("deck");
            if (game.Poker != null) keys.Add("poker");
            if (seat >= 0) keys.AddRange(new[] { "hand", "cowardUsed", "switched", "myTurn" });
            CollectionAssert.AreEquivalent(keys, view.Keys);
            Assert.AreEqual(game.Mode == GameMode.Deck ? "deck" : "poker", view["mode"]);
            Assert.AreEqual((double)seat, view["me"]);
            Assert.AreEqual((double)game.Version, view["v"]);
            Assert.That(view["phase"], Is.EqualTo("turn").Or.EqualTo("busy").Or.EqualTo("over"));
            var players = Arr(view["players"]);
            Assert.AreEqual(4, players.Count);
            for (int i = 0; i < players.Count; i++)
            {
                var player = Obj(players[i]);
                var publicKeys = new List<string> { "pid", "name", "emoji", "human", "alive", "cards", "shots" };
                if (game.Poker != null) publicKeys.AddRange(new[] { "bet", "folded", "coward", "allin" });
                CollectionAssert.AreEquivalent(publicKeys, player.Keys, "no hand, network key or gun secret may appear in a player summary");
                Assert.AreEqual((double)game.Players[i].Hand.Count, player["cards"]);
            }
            if (seat >= 0) CheckCards(game.Players[seat].Hand, Arr(view["hand"]));
            if (game.Deck != null)
            {
                var deck = Obj(view["deck"]);
                CollectionAssert.AreEquivalent(new[] { "table", "pile", "last", "composition", "maxPlayCards", "finalClaim", "roundWinner" }, deck.Keys);
                CollectionAssert.AreEquivalent(new[] { "K", "Q", "A", "J" }, Obj(deck["composition"]).Keys);
                Assert.AreEqual(game.MaxPlayCards, (int)(double)deck["maxPlayCards"]);
                Assert.AreEqual(GameEngine.FinalClaim(game), (int)(double)deck["finalClaim"]);
                Assert.AreEqual(game.Deck.Table.Code, deck["table"]);
                if (deck["last"] != null) CollectionAssert.AreEquivalent(new[] { "pid", "n" }, Obj(deck["last"]).Keys);
            }
            if (game.Poker != null)
            {
                var poker = Obj(view["poker"]);
                CollectionAssert.AreEquivalent(new[] { "stage", "board", "allin", "pot" }, poker.Keys);
                CheckCards(game.Poker.Board.GetRange(0, game.Poker.Shown), Arr(poker["board"]));
            }
            foreach (object b in Obj(view["bubbles"]).Values) CollectionAssert.AreEquivalent(new[] { "t", "n" }, Obj(b).Keys);
            if (view["fx"] != null) CollectionAssert.AreEquivalent(new[] { "name", "n" }, Obj(view["fx"]).Keys);
            if (game.Scene == null) { Assert.IsNull(view["scene"]); return; }
            var scene = Obj(view["scene"]);
            if (game.Scene.Kind == SceneKind.Pull)
            {
                var sceneKeys = new List<string> { "id", "kind", "pid", "why", "odds", "stage" };
                if (game.Scene.Stage == PullStage.Result) sceneKeys.AddRange(new[] { "dead", "jam", "line" });
                CollectionAssert.AreEquivalent(sceneKeys, scene.Keys, "spin must not reveal its outcome");
                Assert.AreEqual("pull", scene["kind"]);
            }
            else if (game.Scene.Kind == SceneKind.DeckReveal)
            {
                CollectionAssert.AreEquivalent(new[] { "id", "kind", "accused", "caller", "cards", "truth", "table", "lied" }, scene.Keys);
                Assert.AreEqual("deckReveal", scene["kind"]);
                CheckCards(game.Scene.Cards, Arr(scene["cards"]));
            }
            else
            {
                CollectionAssert.AreEquivalent(new[] { "id", "kind", "board", "rows", "winners" }, scene.Keys);
                Assert.AreEqual("showdown", scene["kind"]);
                CheckCards(game.Scene.Board, Arr(scene["board"]));
                var rows = Arr(scene["rows"]);
                Assert.AreEqual(game.Scene.Rows.Count, rows.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = Obj(rows[i]);
                    CollectionAssert.AreEquivalent(new[] { "pid", "hand", "name", "win" }, row.Keys);
                    CheckCards(game.Scene.Rows[i].Hand, Arr(row["hand"]));
                }
            }
        }

        static void CheckCards(List<Card> expected, List<object> actual)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                if (expected[i].IsDeckCard) Assert.AreEqual(expected[i].Code, actual[i]);
                else
                {
                    var card = Obj(actual[i]);
                    CollectionAssert.AreEquivalent(new[] { "r", "s" }, card.Keys);
                    Assert.AreEqual((double)expected[i].Rank, card["r"]);
                    Assert.AreEqual((double)expected[i].Suit, card["s"]);
                }
            }
        }

        [Test]
        public void Punishment_IsPublicHostMetadata_FrozenDuringMatch_AndDoesNotChangeRules()
        {
            var aWire = new FakeTransport(); var bWire = new FakeTransport();
            var a = Room(aWire, true); var b = Room(bWire, true);
            a.Punishment = "moonshine";
            b.Punishment = "revolver";
            Join(a, 1); Join(b, 1);
            a.Tick(0); b.Tick(0);
            Assert.AreEqual("moonshine", aWire.Last(1, "lobby")["punishment"]);
            Assert.AreEqual("revolver", bWire.Last(1, "lobby")["punishment"]);
            Assert.IsTrue(a.Start(1, new Random(37))); Assert.IsTrue(b.Start(1, new Random(37)));
            a.Punishment = "revolver"; a.Punishment = "invalid";
            Assert.AreEqual("moonshine", a.Punishment, "Host cosmetics are frozen during play.");
            long now = 1;
            for (int step = 0; step < 8; step++)
            {
                now = a.Game.Wait != null ? a.Game.Wait.At : now + 100;
                a.Tick(now); b.Tick(now);
                Assert.AreEqual(Protocol.ViewJson(GameEngine.View(a.Game, -1)), Protocol.ViewJson(GameEngine.View(b.Game, -1)));
                Assert.AreEqual(Protocol.ViewJson(GameEngine.View(a.Game, 1)), Protocol.ViewJson(GameEngine.View(b.Game, 1)));
            }
            var state = aWire.Last(1, "state");
            Assert.AreEqual("moonshine", state["punishment"]);
            Assert.IsFalse(Obj(state["v"]).ContainsKey("punishment"), "Cosmetics stay outside the Core view contract.");
            a.BackToLobby(now + 1); a.Punishment = "revolver";
            Assert.AreEqual("revolver", a.Punishment);
            a.Punishment = "invalid";
            Assert.AreEqual("revolver", a.Punishment);
        }

        static HostSession Room(FakeTransport wire, bool hostPlays = false) => new HostSession(wire, new Random(3), "ABCD") { HostPlays = hostPlays };
        static void Join(HostSession room, int connection, long now = 0, string id = null, string code = "ABCD")
        {
            room.OnMessage(connection, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", code)
                .Prop("id", id ?? "device-" + connection).Prop("name", "Phone" + connection).Prop("emoji", "🦊").EndObject().ToString(), now);
        }
        static void SendAction(HostSession room, int connection, GameAction action, long now) =>
            room.OnMessage(connection, "{\"op\":\"act\",\"a\":" + Protocol.ActionJson(action) + "}", now);
        static Dictionary<string, object> Obj(object value) => (Dictionary<string, object>)value;
        static List<object> Arr(object value) => (List<object>)value;

        sealed class FakeTransport : IPeerTransport
        {
            sealed class Frame { public int Connection; public Dictionary<string, object> Message; }
            readonly List<Frame> frames = new List<Frame>();
            public readonly List<int> Closed = new List<int>();
            public readonly List<string> Events = new List<string>();
            public void Send(int connection, string text)
            {
                var message = Obj(JsonReader.Parse(text));
                frames.Add(new Frame { Connection = connection, Message = message });
                Events.Add("send:" + connection + ":" + message["op"]);
            }
            public void Close(int connection)
            {
                Closed.Add(connection);
                Events.Add("close:" + connection);
            }
            public Dictionary<string, object> Last(int connection, string op)
            {
                for (int i = frames.Count - 1; i >= 0; i--)
                    if (frames[i].Connection == connection && (string)frames[i].Message["op"] == op) return frames[i].Message;
                Assert.Fail("No " + op + " message for connection " + connection);
                return null;
            }
        }
    }
}
