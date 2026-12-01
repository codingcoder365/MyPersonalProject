using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class PhoneHostRecoveryTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int, List<string>> Messages = new Dictionary<int, List<string>>();
            public void Send(int connection, string text)
            {
                if (!Messages.ContainsKey(connection)) Messages[connection] = new List<string>();
                Messages[connection].Add(text);
            }
            public void Close(int connection) { }
            public string Last(int connection, string op) => Messages[connection].Last(x => x.StartsWith("{\"op\":\"" + op + "\""));
        }
        static HostSession Room(Wire wire) => new HostSession(wire, new Random(9), "ABCD") { PhoneControlsEnabled = true };
        static void Join(HostSession room, int connection, long now = 0)
            => room.OnMessage(connection, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", room.Code)
                .Prop("id", "private-token-" + connection).Prop("name", "Phone" + connection).Prop("emoji", "🦝")
                .EndObject().ToString(), now);
        static void Command(HostSession room, int connection, string action, long now)
            => room.OnMessage(connection, "{\"op\":\"room\",\"action\":\"" + action + "\"}", now);
        static HostSession.Peer Peer(HostSession room, int connection) => room.Peers.Single(p => p.Connection == connection);

        [Test]
        public void WaitingPhoneRecoversOnlyFinishedAbandonedTableAndGetsPersonalizedPublicView()
        {
            var wire = new Wire(); var room = Room(wire);
            Join(room, 1); Assert.That(room.Start(0), Is.True);
            Join(room, 2, 1); Join(room, 3, 1);
            Assert.That(Peer(room, 2).Seat, Is.EqualTo(-1));
            var commands = new List<string>(); room.PhoneCommandRequested += commands.Add;
            foreach (string action in new[] { "start", "continue", "cancel", "rematch", "invite" }) Command(room, 2, action, 2);
            foreach (string action in new[] { "start", "continue", "cancel", "rematch" }) Command(room, 1, action, 2);
            Assert.That(commands, Is.Empty, "Neither a watcher nor the seated owner can bypass live-match phase gates.");
            room.OnDisconnected(1, 10);
            room.Tick(10009);
            Assert.That(room.Game.Over, Is.False); Assert.That(room.PhoneHostName, Is.EqualTo("Phone1"));
            Command(room, 2, "rematch", 10009); Assert.That(commands, Is.Empty);

            // Expiring the last human ends the bot-filled match through the real engine path.
            room.Tick(10010);
            Assert.That(room.Game.Over, Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 2)), Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 3)), Is.False);
            // The preceding live snapshot was pushed at 10009. Authority changes immediately,
            // but its state envelope still respects the room's normal coalescing interval.
            long deliveredAt = 10010 + room.PushIntervalMs;
            room.Tick(deliveredAt);
            var owner = new ClientSession(_ => { }); var watcher = new ClientSession(_ => { });
            Assert.That(owner.Receive(wire.Last(2, "welcome")), Is.True);
            Assert.That(watcher.Receive(wire.Last(3, "welcome")), Is.True);
            Assert.That(owner.Receive(wire.Last(2, "state")), Is.True, owner.LastError);
            Assert.That(watcher.Receive(wire.Last(3, "state")), Is.True, watcher.LastError);
            Assert.That(owner.IsPhoneHost, Is.True); Assert.That(watcher.IsPhoneHost, Is.False);
            Assert.That(owner.LatestView.Me, Is.EqualTo(-1)); Assert.That(owner.LatestView.Hand, Is.Null);
            Assert.That(wire.Last(2, "state"), Does.Not.Contain("private-token-"));
            Assert.That(wire.Last(3, "state"), Does.Not.Contain("private-token-"));
            room.OnMessage(2, "{\"op\":\"room\",\"action\":\"configure\",\"mode\":\"poker\"}", deliveredAt + 1);
            foreach (string action in new[] { "start", "continue", "cancel" }) Command(room, 2, action, deliveredAt + 1);
            Command(room, 3, "rematch", deliveredAt + 1);
            Assert.That(commands, Is.Empty); Assert.That(room.Mode, Is.EqualTo(GameMode.Deck));
            Command(room, 2, "rematch", deliveredAt + 1);
            Assert.That(commands, Is.EqualTo(new[] { "rematch" }));
            room.BackToLobby(deliveredAt + 2);
            Assert.That(room.IsPhoneHost(Peer(room, 2)), Is.True);
            Assert.That(room.Start(deliveredAt + 3), Is.True);
            Assert.That(Peer(room, 2).Seat, Is.Zero, "Recovery does not reseat anyone until the next match.");
        }

        [Test]
        public void FinishedTableKeepsSeatedGhostAndAllSeatedReconnectReservationsAheadOfWatchers()
        {
            var wire = new Wire(); var room = Room(wire);
            for (int i = 1; i <= 5; i++) Join(room, i);
            Assert.That(room.Start(0), Is.True);
            GameEngine.Forfeit(room.Game, 0, 1);
            Assert.That(room.Game.Over, Is.False);
            room.Tick(2);
            Assert.That(room.IsPhoneHost(Peer(room, 1)), Is.True, "A seated ghost remains the owner.");
            GameEngine.Forfeit(room.Game, new[] { 1, 2 }, 3);
            room.Tick(4);
            Assert.That(room.Game.Over, Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 1)), Is.True);
            var commands = new List<string>(); room.PhoneCommandRequested += commands.Add;
            Command(room, 5, "rematch", 5); Assert.That(commands, Is.Empty);
            Command(room, 1, "rematch", 6); Assert.That(commands, Is.EqualTo(new[] { "rematch" }));
            commands.Clear();
            room.OnDisconnected(1, 10);
            for (int i = 2; i <= 4; i++) room.OnDisconnected(i, 20);
            room.Tick(10009);
            Assert.That(room.PhoneHostName, Is.EqualTo("Phone1"));
            Command(room, 5, "rematch", 10009); Assert.That(commands, Is.Empty);
            room.Tick(10010);
            Assert.That(room.HasPhoneHost, Is.False, "Other seated peers still retain their own reconnect grace.");
            Command(room, 5, "rematch", 10019); Assert.That(commands, Is.Empty);
            Command(room, 5, "rematch", 10020);
            Assert.That(room.IsPhoneHost(Peer(room, 5)), Is.True);
            Assert.That(commands, Is.EqualTo(new[] { "rematch" }));
        }
    }
}
