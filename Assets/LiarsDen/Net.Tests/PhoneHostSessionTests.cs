using System;
using System.Collections.Generic;
using System.Linq;
using LiarsDen.Core;
using NUnit.Framework;

namespace LiarsDen.Net.Tests
{
    public sealed class PhoneHostSessionTests
    {
        sealed class Wire : IPeerTransport
        {
            public readonly Dictionary<int, List<string>> Messages = new Dictionary<int, List<string>>();
            public void Send(int connection, string text)
            { if (!Messages.ContainsKey(connection)) Messages[connection] = new List<string>(); Messages[connection].Add(text); }
            public void Close(int connection) { }
            public string Last(int connection, string op) => Messages[connection].Last(x => x.StartsWith("{\"op\":\"" + op + "\""));
        }
        static HostSession Room(Wire wire, bool enabled = true)
            => new HostSession(wire, new Random(9), "ABCD") { PhoneControlsEnabled = enabled };
        static void Join(HostSession room, int connection, string id = null, long now = 0, string name = null)
            => room.OnMessage(connection, new JsonWriter().BeginObject().Prop("op", "hello").Prop("code", room.Code)
                .Prop("id", id ?? "secret-" + connection).Prop("name", name ?? "Phone" + connection).Prop("emoji", "🦝").EndObject().ToString(), now);
        static void Command(HostSession room, int connection, string action, long now = 1)
            => room.OnMessage(connection, "{\"op\":\"room\",\"action\":\"" + action + "\"}", now);
        static HostSession.Peer Peer(HostSession room, int connection) => room.Peers.Single(p => p.Connection == connection);
        static ClientSession Read(Wire wire, int connection, string message = null)
        {
            var client = new ClientSession(_ => { });
            Assert.That(client.Receive(wire.Last(connection, "welcome")), Is.True, client.LastError);
            if (message != null) Assert.That(client.Receive(message), Is.True, client.LastError);
            return client;
        }

        [Test]
        public void FirstPhoneOwnsCommandsWithoutStartingCoreAndDefaultOnlineRoomsStayDisabled()
        {
            var wire = new Wire(); var room = Room(wire);
            Join(room, 1); Join(room, 2);
            var commands = new List<string>(); room.PhoneCommandRequested += commands.Add;
            Assert.That(room.HasPhoneHost, Is.True); Assert.That(room.IsPhoneHost(Peer(room, 1)), Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 2)), Is.False);
            Command(room, 2, "start"); Command(room, 1, "start"); Command(room, 1, "invite");
            Assert.That(commands, Is.EqualTo(new[] { "start", "invite" }));
            Assert.That(room.Game, Is.Null, "The presenter owns briefing/start transitions, not the transport callback.");
            room.OnMessage(1, "{\"op\":\"room\",\"action\":\"start\",\"pid\":0}", 2);
            Assert.That(commands.Count, Is.EqualTo(2), "Client-supplied authority fields are rejected.");
            Assert.That(Read(wire, 1).IsPhoneHost, Is.True);
            Assert.That(Read(wire, 2).IsPhoneHost, Is.False);

            var online = Room(new Wire(), false); Join(online, 7);
            int calls = 0; online.PhoneCommandRequested += _ => calls++;
            Command(online, 7, "start"); Command(online, 7, "invite");
            Assert.That(calls, Is.Zero); Assert.That(online.HasPhoneHost, Is.False);
            Assert.That(online.SetBriefing(true), Is.False);
        }

        [Test]
        public void ReplacementAndGraceKeepTheSameOwnerButExpiredOwnershipTransfersInJoinOrder()
        {
            var wire = new Wire(); var room = Room(wire);
            Join(room, 1, "owner-token"); Join(room, 2, "next-token");
            var owner = Peer(room, 1); int calls = 0; room.PhoneCommandRequested += _ => calls++;
            Join(room, 11, "owner-token", 10);
            room.OnDisconnected(1, 11); Command(room, 1, "invite", 12);
            Assert.That(calls, Is.Zero); Assert.That(owner.Connected, Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 11)), Is.True);
            room.OnDisconnected(11, 100); room.Tick(10099);
            Assert.That(room.HasPhoneHost, Is.True); Assert.That(room.IsPhoneHost(owner), Is.True);
            Command(room, 2, "invite", 10099); Assert.That(calls, Is.Zero);
            Join(room, 12, "owner-token", 10099); Command(room, 12, "invite", 10100);
            Assert.That(calls, Is.EqualTo(1)); Assert.That(Peer(room, 12), Is.SameAs(owner));
            room.OnDisconnected(12, 20000); room.Tick(30000);
            Assert.That(room.PhoneHostName, Is.EqualTo("Phone2"));
            Join(room, 13, "owner-token", 30001); Command(room, 13, "invite", 30001);
            Assert.That(calls, Is.EqualTo(1));
            Command(room, 2, "invite", 30002); Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void GhostOwnersRemainEligibleAndLiveSpectatorsNeverOwnOrReceivePrivateViews()
        {
            var wire = new Wire(); var room = Room(wire);
            for (int i = 1; i <= 6; i++) Join(room, i);
            Assert.That(room.Start(0), Is.True);
            GameEngine.Forfeit(room.Game, new[] { 0, 1 }, 1);
            int calls = 0; room.PhoneCommandRequested += _ => calls++;
            Command(room, 1, "invite", 2); Assert.That(calls, Is.EqualTo(1));
            room.OnDisconnected(1, 3); room.Tick(10003);
            Assert.That(room.IsPhoneHost(Peer(room, 2)), Is.True, "Seated ghosts can still run the party.");
            Command(room, 2, "invite", 10004); Command(room, 5, "invite", 10004);
            Assert.That(calls, Is.EqualTo(2));
            room.MarkDirty(); room.Tick(10200);
            var owner = Read(wire, 2, wire.Last(2, "state"));
            var watcher = Read(wire, 5, wire.Last(5, "state"));
            Assert.That(owner.IsPhoneHost, Is.True); Assert.That(watcher.IsPhoneHost, Is.False);
            Assert.That(watcher.LatestView.Me, Is.EqualTo(-1)); Assert.That(watcher.LatestView.Hand, Is.Null);
            Assert.That(wire.Last(5, "state"), Is.EqualTo(wire.Last(6, "state")), "Spectator-state sharing remains safe.");
            Assert.That(wire.Last(5, "state"), Does.Not.Contain("secret-"));
            room.OnDisconnected(2, 10300); room.OnDisconnected(3, 10300); room.OnDisconnected(4, 10300);
            room.Tick(20300);
            Assert.That(room.Game.Over, Is.True);
            Assert.That(room.IsPhoneHost(Peer(room, 5)), Is.True, "An abandoned finished table can be recovered.");
            Command(room, 5, "rematch", 20301); Assert.That(calls, Is.EqualTo(3));
        }

        [TestCase("\"mode\":\"poker\",\"punishment\":\"invalid\"")]
        [TestCase("\"mode\":\"poker\",\"fillEmptySeats\":1")]
        [TestCase("\"mode\":\"poker\",\"showRules\":\"false\"")]
        [TestCase("\"mode\":\"poker\",\"unexpected\":true")]
        [TestCase("\"mode\":null")]
        public void InvalidConfigurationIsAtomic(string fields)
        {
            var room = Room(new Wire()); Join(room, 1); int revision = room.LobbyVersion;
            room.OnMessage(1, "{\"op\":\"room\",\"action\":\"configure\"," + fields + "}", 1);
            Assert.That(room.Mode, Is.EqualTo(GameMode.Deck)); Assert.That(room.Punishment, Is.EqualTo("revolver"));
            Assert.That(room.FillEmptySeats && room.ShowQuickRules, Is.True);
            Assert.That(room.LobbyVersion, Is.EqualTo(revision));
        }

        [Test]
        public void ConfigurationCommitsOneLobbyRevisionAndAllPhaseGatesAreAuthoritative()
        {
            var room = Room(new Wire()); Join(room, 1);
            int revision = room.LobbyVersion;
            const string config = "{\"op\":\"room\",\"action\":\"configure\",\"mode\":\"poker\",\"punishment\":\"moonshine\",\"fillEmptySeats\":false,\"showRules\":false}";
            room.OnMessage(1, config, 1);
            Assert.That(room.LobbyVersion, Is.EqualTo(revision + 1));
            Assert.That(room.Mode, Is.EqualTo(GameMode.Poker)); Assert.That(room.Punishment, Is.EqualTo("moonshine"));
            Assert.That(room.FillEmptySeats || room.ShowQuickRules, Is.False);
            var commands = new List<string>(); room.PhoneCommandRequested += commands.Add;
            Command(room, 1, "start"); Command(room, 1, "continue"); Command(room, 1, "rematch"); Command(room, 1, "cancel");
            Assert.That(commands, Is.Empty); Assert.That(room.SetBriefing(true), Is.False);
            Join(room, 2); Command(room, 1, "start"); Assert.That(commands, Is.EqualTo(new[] { "start" }));
            Assert.That(room.SetBriefing(true), Is.True); Assert.That(room.Start(1), Is.False);
            room.ShowQuickRules = true; room.Mode = GameMode.Deck; room.FillEmptySeats = true; room.Punishment = "revolver";
            room.OnMessage(1, "{\"op\":\"room\",\"action\":\"configure\",\"mode\":\"deck\"}", 2);
            Assert.That(room.Mode, Is.EqualTo(GameMode.Poker)); Assert.That(room.FillEmptySeats || room.ShowQuickRules, Is.False);
            Assert.That(room.Punishment, Is.EqualTo("moonshine"));
            Command(room, 1, "start"); Command(room, 1, "invite"); Command(room, 1, "continue"); Command(room, 1, "cancel");
            Assert.That(commands, Is.EqualTo(new[] { "start", "continue", "cancel" }));
            room.SetBriefing(false); Assert.That(room.Start(3), Is.True);
            Assert.That(room.SetBriefing(true), Is.False);
            Command(room, 1, "continue"); Command(room, 1, "start"); Command(room, 1, "rematch");
            Assert.That(commands.Count, Is.EqualTo(3));
            GameEngine.Forfeit(room.Game, 1, 4); Command(room, 1, "rematch", 5);
            Assert.That(commands.Last(), Is.EqualTo("rematch"));
        }

        [Test]
        public void BriefingCanBeCancelledBelowMinimumAndAutomaticallyEndsOnlyAfterAllGraceExpires()
        {
            var room = Room(new Wire()); room.FillEmptySeats = false;
            Join(room, 1); Join(room, 2); room.SetBriefing(true);
            room.OnDisconnected(2, 10); room.Tick(10010);
            Assert.That(room.BriefingActive, Is.True); Assert.That(room.CanStart, Is.False);
            var commands = new List<string>(); room.PhoneCommandRequested += commands.Add;
            Command(room, 1, "continue", 10011); Command(room, 1, "cancel", 10011);
            Assert.That(commands, Is.EqualTo(new[] { "cancel" }));
            room.OnDisconnected(1, 10020); room.Tick(20019); Assert.That(room.BriefingActive, Is.True);
            int version = room.LobbyVersion; room.Tick(20020);
            Assert.That(room.BriefingActive, Is.False); Assert.That(room.HasPhoneHost, Is.False);
            Assert.That(room.LobbyVersion, Is.GreaterThan(version));
        }

        [Test]
        public void CommandAtGraceDeadlineElectsTheNextOwnerBeforeCheckingAuthority()
        {
            var room = Room(new Wire()); Join(room, 1); Join(room, 2);
            room.OnDisconnected(1, 10);
            int calls = 0; room.PhoneCommandRequested += _ => calls++;
            Command(room, 2, "invite", 10009); Assert.That(calls, Is.Zero);
            Command(room, 2, "invite", 10010); Assert.That(calls, Is.EqualTo(1));
            Assert.That(room.IsPhoneHost(Peer(room, 2)), Is.True);
        }

        [Test]
        public void MetadataIsPersonalizedBoundedTransactionalAndBackwardsCompatible()
        {
            var wire = new Wire(); var room = Room(wire); Join(room, 1); Join(room, 2); room.SetBriefing(true); room.Tick(1);
            var host = Read(wire, 1, wire.Last(1, "lobby")); var guest = Read(wire, 2, wire.Last(2, "lobby"));
            Assert.That(host.PhoneControlsEnabled && host.IsPhoneHost && host.BriefingActive && host.ShowQuickRules, Is.True);
            Assert.That(guest.IsPhoneHost, Is.False); Assert.That(guest.PhoneHostName, Is.EqualTo("Phone1"));
            string bad = wire.Last(1, "lobby").Replace("\"showRules\":true", "\"showRules\":1");
            Assert.That(host.Receive(bad), Is.False); Assert.That(host.ShowQuickRules && host.IsPhoneHost, Is.True);
            Assert.That(host.Receive("{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":1,\"roomControls\":false,\"phoneHost\":true}"), Is.False);
            Assert.That(host.IsPhoneHost, Is.True);
            host.Disconnect(); Assert.That(host.PhoneControlsEnabled || host.IsPhoneHost || host.BriefingActive, Is.False);
            var legacy = new ClientSession(_ => { });
            Assert.That(legacy.Receive("{\"op\":\"welcome\",\"code\":\"ABCD\",\"you\":1}"), Is.True);
            Assert.That(legacy.PhoneControlsEnabled || legacy.IsPhoneHost || legacy.BriefingActive, Is.False);
            Assert.That(legacy.ShowQuickRules, Is.True);
        }
    }
}
