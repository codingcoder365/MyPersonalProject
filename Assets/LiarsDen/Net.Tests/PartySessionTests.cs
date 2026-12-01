using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class PartySessionTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int, List<string>> Messages = new Dictionary<int, List<string>>();
            public void Send(int connection, string text) { if (!Messages.ContainsKey(connection)) Messages[connection] = new List<string>(); Messages[connection].Add(text); }
            public void Close(int connection) { }
            public string Last(int connection, string op) => Messages[connection].Last(x => x.StartsWith("{\"op\":\"" + op + "\""));
        }
        static void Join(HostSession room, int conn, string id, long now = 0, string name = null)
            => room.OnMessage(conn, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", room.Code)
                .Prop("id", id).Prop("name", name ?? "P" + conn).Prop("emoji", "🦝").EndObject().ToString(), now);
        static ClientSession Client(HostSession room, Wire wire, int conn)
        {
            var client = new ClientSession(_ => { });
            Assert.That(client.Receive(wire.Last(conn, "welcome")), Is.True);
            return client;
        }

        [Test]
        public void LobbyBotsChoiceCountsConnectedHumansAndIsFrozenDuringMatch()
        {
            var wire = new Wire(); var room = new HostSession(wire, new Random(7), "ABCD");
            Assert.That(room.FillEmptySeats, Is.True);
            room.FillEmptySeats = false;
            Join(room, 1, "one"); Assert.That(room.CanStart, Is.False);
            Join(room, 2, "two"); Assert.That(room.CanStart, Is.True);
            room.OnDisconnected(2, 1); Assert.That(room.CanStart, Is.False);
            Join(room, 3, "two", 2); Assert.That(room.Start(3), Is.True);
            room.FillEmptySeats = true; Assert.That(room.FillEmptySeats, Is.False);
            Assert.That(room.Game.Players.Count(p => p.Participating), Is.EqualTo(2));
            var client = Client(room, wire, 1);
            Assert.That(client.Receive(wire.Last(1, "state")), Is.True, client.LastError);
            Assert.That(client.FillEmptySeats, Is.False);
            Assert.That(client.LatestView.Players[2].Participating, Is.False);
        }

        [Test]
        public void GraceReconnectSurvivesButHumansOnlyExpiryForfeitsAndScoresOnce()
        {
            var wire = new Wire(); var room = new HostSession(wire, new Random(7), "ABCD") { FillEmptySeats = false };
            Join(room, 1, "secret-one"); Join(room, 2, "secret-two"); room.Start(0);
            room.OnDisconnected(2, 10); room.Tick(10009);
            Assert.That(room.Game.Players[1].Alive, Is.True);
            Join(room, 3, "secret-two", 10009); Assert.That(room.Peers.Single(p => p.ClientId == "secret-two").Seat, Is.EqualTo(1));
            room.OnDisconnected(3, 10010); room.Tick(20010);
            Assert.That(room.Game.Over, Is.True);
            Assert.That(room.Game.Players[1].Human, Is.True);
            Assert.That(room.Game.Result.Winner, Is.Zero);
            Assert.That(room.Matches, Is.EqualTo(1));
            Assert.That(room.Scores.Single(s => s.Name == "P1").Wins, Is.EqualTo(1));
            room.Tick(30000); room.MarkDirty(); room.Tick(30001);
            Assert.That(room.Matches, Is.EqualTo(1));
            string state = wire.Last(1, "state");
            Assert.That(state, Does.Not.Contain("secret-one").And.Not.Contain("secret-two"));
            var client = Client(room, wire, 1);
            Assert.That(client.Receive(state), Is.True, client.LastError);
            Assert.That(client.Matches, Is.EqualTo(1));
            Assert.That(client.Scores.Sum(x => x.Wins), Is.EqualTo(1));
        }

        [TestCase(2)]
        [TestCase(3)]
        public void FriendsOnlyPokerStartAndDealRoundTripWithNeutralEmptySlotsAndPrivateHands(int humans)
        {
            var wire = new Wire();
            var room = new HostSession(wire, new Random(7), "ABCD") { FillEmptySeats = false, Mode = GameMode.Poker };
            var clients = new List<ClientSession>();
            for (int connection = 1; connection <= humans; connection++)
            {
                Join(room, connection, "private-identity-" + connection);
                clients.Add(Client(room, wire, connection));
            }
            Assert.That(room.Start(0, new Random(8)), Is.True);
            Join(room, 99, "watcher", 1); // A mid-game join remains a spectator even with empty slots.
            var watcher = Client(room, wire, 99);
            for (int stage = 0; stage < 2; stage++)
            {
                if (stage == 1) room.Tick(room.Game.Wait.At);
                for (int connection = 1; connection <= humans; connection++)
                {
                    var client = clients[connection - 1];
                    string message = wire.Last(connection, "state");
                    Assert.That(client.Receive(message), Is.True, client.LastError);
                    var view = client.LatestView;
                    Assert.That(view.Me, Is.EqualTo(connection - 1));
                    Assert.That(view.Hand.Count, Is.EqualTo(stage == 0 ? 0 : 2));
                    CollectionAssert.AreEqual(room.Game.Players[view.Me].Hand, view.Hand);
                    Assert.That(message, Does.Not.Contain("private-identity-"));
                    foreach (var player in view.Players.Skip(humans))
                    {
                        Assert.That(player.Participating, Is.False);
                        Assert.That(player.Alive || player.Human || player.Folded || player.Coward || player.AllIn, Is.False);
                        Assert.That(player.Cards + player.Shots + player.Bet, Is.Zero);
                    }
                }
                Assert.That(watcher.Receive(wire.Last(99, "state")), Is.True, watcher.LastError);
                Assert.That(watcher.LatestView.Me, Is.EqualTo(-1));
                Assert.That(watcher.LatestView.Hand, Is.Null);
                Assert.That(watcher.SendAction(GameAction.Call()), Is.False);
                var raw = (Dictionary<string, object>)JsonReader.Parse(Protocol.ViewJson(watcher.LatestView));
                Assert.That(raw.ContainsKey("hand"), Is.False);
                var slots = (List<object>)raw["players"];
                foreach (Dictionary<string, object> slot in slots) Assert.That(slot.ContainsKey("hand"), Is.False);
                if (stage == 1)
                {
                    Assert.That(room.Game.Poker.Folded[humans], Is.True, "Internal queue exclusion is unchanged.");
                    ((Dictionary<string, object>)slots[humans])["folded"] = true;
                    Assert.That(ViewReader.TryRead(raw, out _, out var error), Is.False, "Strict inactive-slot validation must stay in force.");
                    Assert.That(error, Does.Contain("inactive player slot"));
                }
            }
        }

        [Test]
        public void SimultaneousExpiryAwardsHouseAndDefaultStillUsesBotTakeover()
        {
            var wire = new Wire(); var room = new HostSession(wire, new Random(4), "ABCD") { FillEmptySeats = false };
            Join(room, 1, "a"); Join(room, 2, "b"); room.Start(0);
            room.OnDisconnected(1, 1); room.OnDisconnected(2, 1); room.Tick(10001);
            Assert.That(room.Game.Result.Winner, Is.EqualTo(-1));
            Assert.That(room.Scores.Single(x => x.Wins == 1).Name, Is.EqualTo("The House"));
            var bots = new HostSession(wire, new Random(4), "ABCD") { HostPlays = true };
            Join(bots, 4, "c"); bots.Start(0); bots.OnDisconnected(4, 1); bots.Tick(10001);
            Assert.That(bots.Game.Players[1].Human, Is.False);
            Assert.That(bots.Game.Players[1].Alive, Is.True);
        }

        [Test]
        public void ScoresRetainIdentityAcrossRematchDepartureRenameAndResetForNewRoom()
        {
            var wire = new Wire(); var room = new HostSession(wire, new Random(4), "ABCD") { FillEmptySeats = false };
            Join(room, 1, "a"); Join(room, 2, "b"); room.Start(0);
            GameEngine.Forfeit(room.Game, 0, 1); room.Tick(1);
            int id = room.Scores.Single(s => s.Name == "P2").Id;
            room.BackToLobby(2); room.OnDisconnected(2, 3); room.Tick(10003);
            Join(room, 3, "b", 10004, "Renamed"); Assert.That(room.Start(10005), Is.True);
            Assert.That(room.Scores.Single(s => s.Id == id).Name, Is.EqualTo("Renamed"));
            Assert.That(room.Scores.Single(s => s.Id == id).Wins, Is.EqualTo(1));
            GameEngine.Forfeit(room.Game, 0, 10006); room.BackToLobby(10007);
            Assert.That(room.Matches, Is.EqualTo(2));
            Assert.That(room.Scores.Single(s => s.Id == id).Wins, Is.EqualTo(2));
            var fresh = new HostSession(new Wire(), new Random(4), "ABCD");
            Assert.That(fresh.Matches, Is.Zero); Assert.That(fresh.Scores, Is.Empty);
        }

        [Test]
        public void ScoreParserIsBoundedTransactionalAndBackwardCompatible()
        {
            var client = new ClientSession(_ => { });
            Assert.That(client.Receive("{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":1}"), Is.True);
            const string lobby = "{\"op\":\"lobby\",\"code\":\"ABCD\",\"mode\":\"deck\",\"seated\":true,\"waiting\":0,\"names\":[\"P1\",\"P2\"]";
            Assert.That(client.Receive(lobby + ",\"fillEmptySeats\":false,\"matches\":1,\"scores\":[{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true}]}"), Is.True, client.LastError);
            Assert.That(client.LobbyCanStart, Is.True);
            Assert.That(client.Receive(lobby + ",\"matches\":0,\"scores\":[{\"id\":1,\"name\":\"P1\",\"emoji\":\"a\",\"wins\":1,\"human\":true}]}"), Is.False);
            Assert.That(client.Matches, Is.EqualTo(1));
            Assert.That(client.Receive(lobby + ",\"fillEmptySeats\":\"false\"}"), Is.False);
            Assert.That(client.Receive(lobby + "}"), Is.True);
            Assert.That(client.FillEmptySeats, Is.True); Assert.That(client.Scores, Is.Empty); Assert.That(client.Matches, Is.Zero);
        }
    }
}
